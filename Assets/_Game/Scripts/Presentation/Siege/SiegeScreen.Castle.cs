using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private int _castleTier;
        private Image _gateGlow;
        private readonly List<Flipbook> _fires=new();
        private readonly List<Flipbook> _banners=new();
        private readonly List<RectTransform> _cinders=new();
        private Flipbook _gate;
        private bool _castleUnavailable;

        private void UpdateCastle()
        {
            int stage=(_run.Wave-1)%10+1;
            int tier=stage==10 ? 4 : stage>=7 ? 3 : stage>=4 ? 2 : 1;
            if (_castleTier==tier) return;
            _castleTier=tier;
            _castleUnavailable=false;
            try { BuildCastle(tier); }
            catch (System.Exception error) { DisableCastle("build",error); }
        }

        // A missing decorative frame must not interrupt the shop or stop the next wave.
        // Skip this tier after a failure. The next tier creates a fresh set of views.
        private void DisableCastle(string stage,System.Exception error)
        {
            _castleUnavailable=true;
            _fortArt.Clear();
            if (_castle) _castle.gameObject.SetActive(false);
            Debug.LogError($"[Siege] Castle {stage} wave={_run.Wave} tier={_castleTier}\n{error}",this);
        }

        private void BuildCastle(int tier)
        {
            Clear(_castle);
            _castle.gameObject.SetActive(true);
            _fires.Clear();
            _banners.Clear();
            _cinders.Clear();
            var wall=Node(_castle,"CastleTier"+tier,800,450,1600,900);
            wall.anchoredPosition=Vector2.zero;
            _fortArt.Clear();
            _court.color=Ink(tier switch { 2=>"#D6D3F7",3=>"#B8A8DA",4=>"#F49FAF",_=>"#FFFFFF" });

            // Keep the lane and deployment area clear. Objects follow the slope of the parapet.
            void Fire(float x,float y,float side)
            {
                Halo(wall,x,y-3,side*1.68f,side*1.87f,"#FF8D3B7C");
                _fires.Add(ClipAt(wall,"Ember",x,y,side));
            }
            void Flag(float x,float y,float side) => _banners.Add(ClipAt(wall,"Standard",x,y,side));
            void Tower(float x,float baseY,float side)
            {
                ClipAt(wall,"Tower",x,baseY-side*.5f,side,tier==4 ? "#F6ABC4" : "#D1C7FF");
                Halo(wall,x,baseY-23,side*.39f,side*.47f,tier==4 ? "#FA733580" : "#9781D989");
            }

            if (tier==4)
            {
                Halo(wall,1008,166,434,310,"#FA5926B2");
                Eclipse(wall);
                Halo(wall,89,461,345,493,"#FE530795");
                _gate=ClipAt(wall,"Gate",76,452,160);
            }
            _gateGlow=Halo(wall,75,478,196,212,tier==4 ? "#FF9033" : "#C38FEB");

            if (tier>=2)
            {
                Flag(286,285,96);
                Flag(596,257,96);
                Flag(94,343,96);
                for (int i=0;i<4;i++) Flag(156+364*i,787-(156+364*i)*.085f,i==0 ? 76 : 96);
                Fire(167,495,72);
                Fire(37,535,68);
            }
            if (tier>=3)
            {
                Tower(364,315,197);
                Tower(670,288,169);
                Tower(1311,229,117);
                Fire(241,299,48);
                Fire(447,281,48);
                Fire(749,258,48);
                Fire(941,245,48);
            }
            if (tier==4)
            {
                Flag(1091,220,86);
                Flag(1373,197,84);
                Fire(1241,216,48);
                Fire(1497,199,48);
                Fire(27,373,54);
                Fire(130,373,54);
            }
            foreach(RectTransform piece in wall)
                _fortArt.Add((piece,piece.anchoredPosition.x+800));
            LayoutLandscape();
            for (int i=0;i<(tier==4 ? 22 : (tier-1)*4);i++)
            {
                float side=2+(i%3)*2;
                var ember=Pic(wall,null,0,0,side,side,i%2==0 ? "#FFB552" : "#FF7450");
                _cinders.Add(ember);
            }
            AnimateCastle();
        }

        private void Eclipse(RectTransform wall)
        {
            // Match the existing moon and let the lower ridge break its silhouette.
            const string key="Fx/Eclipse";
            if (!_sprites.TryGetValue(key,out var moon))
            {
                const int side=48;
                var tex=new Texture2D(side,side,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                var rim=Ink("#FFAC44");
                var edge=Ink("#FF5F2E");
                var core=Ink("#561832");
                var cloud=Ink("#842739");
                for(int y=0;y<side;y++)
                for(int x=0;x<side;x++)
                {
                    float r=new Vector2(x-23.5f,y-23.5f).magnitude;
                    float horizon=12+Mathf.Abs(x-25)*.19f+Mathf.Sin(x*2);
                    Color pixel=Color.clear;
                    if (y>=horizon && r<22)
                    {
                        bool band=y==16 && x<34 || y==19 && x>19 || y==24 && x<17;
                        pixel=r>20 ? rim : r>18 ? edge : band ? cloud : core;
                    }
                    tex.SetPixel(x,y,pixel);
                }
                tex.Apply(false,true);
                moon=Sprite.Create(tex,new Rect(0,0,side,side),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                _sprites.Add(key,moon);
            }
            var disc=Pic(wall,null,1008,168,96,96).GetComponent<Image>();
            disc.name="Eclipse";
            disc.sprite=moon;
        }

        private void AnimateCastle()
        {
            if (_castleUnavailable) return;
            try { TickCastle(); }
            catch (System.Exception error) { DisableCastle("animate",error); }
        }

        private void TickCastle()
        {
            float time=_fxTime;
            Opacity(_gateGlow,.26f+.08f*Mathf.Sin(time*2.7f));
            if (_castleTier==4) _gate.Loop(time*1.38f);
            for(int i=0;i<_fires.Count;i++) _fires[i].Loop(time*1.92f+i*.37f);
            for(int i=0;i<_banners.Count;i++) _banners[i].Loop(time*1.12f+i*.14f);
            for(int i=0;i<_cinders.Count;i++)
            {
                float t=Mathf.Repeat(time*(.54f+.09f*(i%4))+i*.615f,1);
                float x=16+(i*67)%182+16*Mathf.Sin(t*5+i);
                float y=520-(135+11*(i%11))*t;
                _cinders[i].anchoredPosition=new Vector2(FortX(x),450-y);
                _cinders[i].localScale=Vector3.one*Mathf.Sin(Mathf.PI*t);
            }
        }
    }
}
