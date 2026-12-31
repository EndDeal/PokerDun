using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _focusLayer;
        private readonly RectTransform[] _focusTiles=new RectTransform[5];
        private Vector2 _revealPoint;
        private bool _holdFocus;

        private static bool Affected(SiegeUnit u,int clan) =>
            u.Ally && u.Hp>0 && (clan==4 ? u.Hp<u.MaxHp : u.Clan==clan);

        private string FocusRoster(int clan)
        {
            var groups=_run.Units.Where(u=>Affected(u,clan)).GroupBy(u=>u.Key)
                .OrderByDescending(g=>g.Count()).ToArray();
            if (groups.Length==0) return clan==4 ? "부상자 없음" : "이후 소환하는 몬스터에도 적용";
            string roster=string.Join("     ",groups.Take(4).Select(g=>$"{UnitName(g.Key)} {g.Count()}"));
            return groups.Length>4 ? roster+"    외 "+(groups.Length-4)+"종" : roster;
        }

        private void SetFocus(int clan)
        {
            if (_focus==clan) return;
            if (_focus>=0 && _focusTiles[_focus]) _focusTiles[_focus].gameObject.SetActive(false);
            _focus=clan;
            Clear(_focusLayer);
            foreach(var a in _actors)
                a.TrackFade.alpha=clan<0 || Affected(a.Unit,clan) ? 1 : .25f;
            if (clan<0) return;
            _focusTiles[clan].gameObject.SetActive(true);
            string tint=clan==4 ? "#75F6E9" : Tints[clan];
            string name=clan==4 ? "부상" : Symbols[clan]+" "+Tribes[clan];
            int count=_actors.Count(a=>Affected(a.Unit,clan));
            bool dense=count>15 && clan!=4;
            foreach(var a in _actors)
            {
                if (!Affected(a.Unit,clan)) continue;
                float size=a.Root.sizeDelta.x;
                var mark=Node(_focusLayer,"FocusMark_"+a.Unit.Id,a.Point.x,a.Point.y,0,0);
                float width=Mathf.Clamp(size*.78f,47,83);
                var loop=Pic(mark,null,0,-4,width,dense ? 10 : 14,dense ? tint+"AC" : tint).GetComponent<Image>();
                loop.sprite=FocusRing();
                if (dense) { loop.name="TargetRing"; continue; }
                // Keep each arrow clear of the preceding row's feet and health bar.
                var position=FocusPosition(a,size);
                var badge=Node(mark,"TargetMarker",position.x,position.y,0,0);
                if (clan==4)
                {
                    Pic(badge,null,0,0,23,11,"#201126");
                    Pic(badge,null,0,0,11,23,"#201126");
                    Pic(badge,null,0,0,19,7,tint);
                    Pic(badge,null,0,0,7,19,tint);
                }
                else
                {
                    if (position.x!=0) badge.localRotation=Quaternion.Euler(0,0,-Mathf.Sign(position.x)*90);
                    for(int j=0;j<5;j++) Pic(badge,null,0,3*j-6,26-5*j,4,"#1B0F28");
                    for(int j=0;j<3;j++) Pic(badge,null,0,3*j-4,17-5*j,3,tint);
                }
            }
            var label=Pic(_focusLayer,null,800,163,354,59,"#140F23DF");
            label.localScale=Vector3.one*.90f;
            Label(label,$"{name}  {count}마리",177,29,320,49,29,tint,true).name="FocusCount";
        }

        private Vector2 FocusPosition(Actor target,float size)
        {
            // Test overhead and both flanks. Score in field coordinates, independent of screen scale.
            var best=new Vector2(0,-Mathf.Min(size*.73f,90)-10);
            float bestScore=float.NegativeInfinity;
            for (int i=0;i<5;i++)
            {
                float flank=(i%2==1 ? 1 : -1)*(size*.39f+9);
                var option=i==0 ? best : new Vector2(flank,-size*(i<3 ? .36f : .24f));
                var point=target.Point+option;
                float space=12;
                foreach (var other in _actors)
                {
                    if (other==target || other.Unit.Hp<=0) continue;
                    float h=other.Root.sizeDelta.y;
                    Vector2 diff=point-other.Point;
                    float body=Mathf.Max(Mathf.Abs(diff.x)-h*.33f-12,Mathf.Abs(diff.y+h*.32f)-h*.32f-10);
                    Vector2 hp=point-new Vector2(800+other.Track.anchoredPosition.x,450-other.Track.anchoredPosition.y);
                    float bar=Mathf.Max(Mathf.Abs(hp.x)-35,Mathf.Abs(hp.y)-16);
                    space=Mathf.Min(space,Mathf.Min(body,bar));
                }
                if (space>bestScore) { best=option; bestScore=space; }
                if (space>=1) break;
            }
            return best;
        }

        private Sprite FocusRing()
        {
            const string key="FocusRing";
            if (_sprites.TryGetValue(key,out var ring)) return ring;
            var tex=new Texture2D(40,12,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
            for(int y=0;y<12;y++)
            for(int x=0;x<40;x++)
            {
                float r=new Vector2((x-19.5f)/20,(y-5.5f)/6).sqrMagnitude;
                tex.SetPixel(x,y,r>1 || r<.30f ? Color.clear :
                    r>.83f || r<.45f ? Ink("#271533") : Color.white);
            }
            tex.Apply(false,true);
            ring=Sprite.Create(tex,new Rect(0,0,40,12),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            _sprites.Add(key,ring);
            return ring;
        }
    }
}
