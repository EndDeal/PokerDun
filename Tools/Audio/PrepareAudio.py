"""Prepare Siege audio from the private Sound takes (Python + NumPy + FFmpeg)."""
from pathlib import Path
import hashlib, os, subprocess, wave
import numpy as np

root = Path(__file__).resolve().parents[2]
source = root / 'Builds/Music-Audition-01/_source'
assets = root / 'Assets/_Game/Resources/SiegeAudio'
work = root / 'Logs/AudioQA'
work.mkdir(exist_ok=True, parents=True)
ffmpeg = os.getenv('FFMPEG', 'ffmpeg')
music = {'Title':('B1',50,.24), 'Table':('A1',60,.12), 'Battle':('A2',60,.14),
         'Merchant':('A3',24,.12), 'Elite':('B4',30,.18), 'Lance':('A5',24,.12),
         'Emperor':('A6',60,.36), 'Won':('A7',9,0), 'Lost':('B8',7.5,0)}
manifest = []
def read(name, rate, channels):
    data = subprocess.check_output([ffmpeg,'-v','error','-i',str(source/(name+'.wav')),
        '-ar',str(rate),'-ac',str(channels),'-f','f32le','-'])
    return np.frombuffer(data,dtype='<f4').reshape(-1,channels).copy()

def write(path,x,rate):
    path.parent.mkdir(exist_ok=True,parents=True)
    y = np.asarray(np.rint(x*32767), dtype='<i2')
    assert np.max(abs(x)) < 1
    with wave.open(str(path),'wb') as out:
        out.setparams((1 if x.ndim==1 else x.shape[1],2,rate,0,'NONE',''))
        out.writeframes(y.tobytes())

def emit(group,key,x,rate):
    path = assets/group/(key+'.wav')
    write(path,x,rate)
    manifest.append(f'{hashlib.sha256(path.read_bytes()).hexdigest()}  {group}/{key}.wav')
    # Keep the decoded samples exact, including the transition across the loop.
    meta = Path(str(path)+'.meta')
    if not meta.exists():
        guid = hashlib.sha256(('PokerDun/SiegeAudio/'+group+'/'+key).encode()).hexdigest()[:32]
        meta.write_text(f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: {rate}
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  ambisonic: 0
  loadInBackground: 0
  useHardware: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
""",encoding='ascii')

# Match the musical phrase length. Wrap the following phrase over the head,
# leaving the last sample and the first sample consecutive in the source.
rate = 32000
joins = []
for title,(take,seconds,fade) in music.items():
    raw = read(take,rate,2)
    length=int(rate*seconds)
    x = raw[:length].copy()
    if fade:
        n = int(fade*rate)
        weight = np.linspace(0,1,n)[:,None]
        weight = (1-np.cos(weight*np.pi))*.5
        x[:n] = raw[length:length+n]*(1-weight)+x[:n]*weight
        assert np.array_equal(x[0],raw[length])
    gain = {'B1':-1,'A1':6,'A2':7,'A3':0,'B4':-4,'A5':4,'A6':0,'A7':-5,'B8':-3}[take]
    x *= min(10**(gain/20),.76/np.max(abs(x)))
    if fade:
        clip = np.concatenate([x[-rate*2:],x[:rate*2]])
        joins.append(clip)
        step = max(abs(x[0]-x[-1]))
        assert step <= np.max(abs(np.diff(clip,axis=0)))
        print(title,length,'frames, seam',round(float(step),6))
    emit('Music',title,x,rate)
write(work/'Seams.wav',np.concatenate(joins),rate)

rate=24000
def sample(take,a,b):
    v=bank[take][round(a*rate):round(b*rate)].copy()
    v-=v.mean()
    return v/max(abs(v))

bank={k:read(k,rate,1)[:,0] for k in ['Paper','Crystal','Steel','Flame','Flask','Rock','Wild','Cat']}
paper=sample('Paper',.20,.38)
snap=sample('Paper',2.92,3.14)
gem=sample('Crystal',.18,.92)
spark=sample('Crystal',1.98,2.65)
blade=sample('Steel',.17,.54)
clink=sample('Steel',1.63,2.08)
metal=sample('Steel',2.85,3.3)
wind=sample('Flame',.17,.82)
fire=sample('Flame',2.84,3.52)
glass=sample('Flask',.15,.49)
pop=sample('Flask',1.53,1.81)
rock=sample('Rock',.14,.57)
stone=sample('Rock',2.81,3.29)
wolf=sample('Wild',.02,.44)
cat=sample('Cat',.24,1.03)
kitten=sample('Cat',2.78,3.59)

# Short unpitched Foley and designed resonances, mixed offline, never on the game thread.
def layer(x,speed=1,level=1,delay=0):
    y = np.interp(np.arange(0,len(x)-1,speed),np.arange(len(x)),x)
    return np.pad(y*level,(round(delay*rate),0))
def pulse(hz,duration,sweep=.4):
    t=np.arange(round(rate*duration))/rate
    return np.sin(2*np.pi*hz*t*(1-sweep*t/duration))*np.exp(-5*t/duration)
def fx(name,*layers):
    y=np.zeros(max(map(len,layers)))
    for v in layers: y[:len(v)]+=v
    y-=y.mean()
    y[:36]*=np.linspace(0,1,36)
    y[-360:]*=np.linspace(1,0,360)
    peak=max(abs(y))
    rms=np.sqrt(np.mean(y*y))
    y*=min(.68/peak,.105/rms)
    emit('Fx',name,y,rate)

for i,speed in enumerate([.9,1.03,1.18]):
    fx('Deal'+str(i),layer(paper,speed),layer(wind,3.7,.13))
    fx('Flip'+str(i),layer(snap,speed),layer(paper,speed*.77,.6,.035),layer(wind,3,.2))
    fx('Hit'+str(i),layer([rock,stone,paper][i],speed*1.6),layer([blade,clink,metal][i],speed,.39),pulse(143+i*19,.12))
    fx('Sun'+str(i),layer(wind,2.2-i*.3),layer(metal,1.4-.23*i,.85,.055),pulse(170-i*30,.23))
fx('Heartbeat',pulse(94,.21,.30),layer(rock,1.6,.24))
fx('OpenAll',*[layer(paper,.9+i*.06,.75,.025*i) for i in range(5)])
fx('Click',layer(snap,1.7),layer(glass,2.1,.16))
fx('Page',layer(wind,3.8,.5),layer(paper,.7))
fx('Speed',layer(snap,1.45),layer(snap,1.85,.72,.06))
fx('Pause',layer(paper,.84),layer(pop,.72,.32))
fx('Place',layer(rock,1.48),layer(paper,.87,.72))
fx('Reward',layer(rock,1.13),layer(gem,.93,.64,.12))
fx('Set2',layer(glass,1.21),layer(spark,1.21,.52,.085))
fx('Set4',layer(glass,.9),layer(fire,1.43,.38),layer(gem,.8,.59,.12))
fx('ProcAlt',layer(gem,1.37),layer(snap,.91,.28))
fx('CritAlt',layer(metal,1.22),layer(paper,.89,.41))
fx('GuardAlt',layer(clink,.77),layer(stone,1.81,.54))
fx('Dismiss',layer(paper,.85),layer(wind,2.8,.25))
fx('Start',layer(wind,1.8),layer(metal,.87,.42,.07))
fx('Seal',layer(gem,.61),layer(stone,1,.35),pulse(91,.54))
for i in range(10):
    parts=[layer(paper,.8+.04*i),pulse(145+5*i,.13+i*.018)]
    if i>0: parts.append(layer(glass,1.5-i*.067,.22+i*.07,.02))
    if i in (2,3,6,7): parts.append(layer(snap,.82,.62,.085))
    if i>=4: parts.append(layer(spark,.84+i*.08,.56,.058))
    if i>=6: parts.append(layer(fire,1.24,.5))
    if i==9: parts.append(layer(gem,.65,.84,.17))
    fx('Hand'+str(i),*parts)
for clan,body,extra in [('h',wolf,rock),('c',clink,wind[::-1]),('d',stone,rock),('s',fire,metal)]:
    for grade in range(3):
        parts=[layer(body,1.18-.16*grade),layer(extra,1.4,.45,.08)]
        if grade>0: parts.append(layer(gem,1.2,.28))
        if grade==2: parts.extend([layer(wind,.82,.53),pulse(102,.42)])
        fx('Summon'+clan+str(grade),*parts)
fx('Hello',cat)
fx('Thanks',kitten)
fx('Buy',glass,layer(pop,1.1,.8,.096))
fx('Sell',layer(glass,1.25),layer(glass,1.6,.68,.084))
fx('Relic',gem,layer(pop,1,.48))
fx('Proc',layer(spark,1.34),layer(snap,.78,.33))
fx('Crown',layer(gem,.8),layer(fire,.8,.32),layer(glass,.9,.64,.14))
fx('Heal',layer(spark[::-1],1.4),layer(pop,1,.7,.37))
for i in range(4): fx('Upgrade'+str(i),layer([wolf,clink,stone,fire][i],1.4,.45),layer(gem,1.18,.54,.085))
for i,v in enumerate([metal,gem,fire,blade,pop,spark],1):
    fx('Drink'+str(i),layer(pop,1.13),layer(v,.77,.78,.076),layer(glass,1.23,.45))
for key,a,b,speed in [('Guard',metal,clink,.85),('Crit',blade,snap,1.15),('Combo',snap,blade,1.42),
 ('Revive',wind[::-1],gem,.94),('Breath',fire,rock,.74),('Cleave',blade,wind,.62),('Bolt',spark,wind,1.85),
 ('Area',rock,metal,.9),('Damage',stone,fire,.72),('LanceHit',blade,gem,.82),
 ('WarnSun',metal[::-1],fire,.89),('WarnLance',spark[::-1],blade,1.13)]:
    fx(key,layer(a,speed),layer(b,1.1,.55,.075))
(work/'Manifest.sha256').write_text('\n'.join(manifest)+'\n')
print('Total',len(manifest))
