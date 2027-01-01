using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private Image _court;
        private RectTransform _castle, _summonFx, _summonStage, _procFx;
        private Sprite _glow;
        private readonly Dictionary<string,Sprite[]> _strips = new();
        private float _fxTime;

        private void DetachRun()
        {
            if (_wired==null) return;
            _wired.Cue-=ShowCue;
            _wired.RelicTriggered-=CountHonorRelic;
            _wired.RelicTriggered-=QueueRelic;
        }

        private void ResetEffects()
        {
            ResetEliteFloor();
            ClearKingFinish();
            _lastKingPotion=PokerDungeon.Application.Siege.SiegePotion.None;
            _lastKingStrike=null;
            _lastKingWave=0;
            _paradeRun=null;
            _fxTime=0;
            _nextCrowdShield=_nextWardLink=0;
            _castleTier=0;
            ClearRelics();
        }

        private void AdvanceEffects()
        {
            if (_guide || _settings || _paused || _run.Phase is "lost" or "won") return;
            // Pure presentation time. Doubling battle speed never shortens the icon pulse.
            _fxTime+=Mathf.Min(.08f,Time.unscaledDeltaTime);
            if (_kingFinish) AdvanceKingFinish();
            if (_run.Phase=="offer") AnimateOffer();
            AnimateCastle();
            AdvanceSummon();
            ShowRelicCues();
        }

        // Fx sheets are square cells in one row. Unlike unit sheets they have no fixed frame count.
        private Sprite[] Strip(string key)
        {
            bool unit=key.StartsWith("Units/",StringComparison.Ordinal);
            // Reuse full paths for relic pulses and their per-target effects on cache hits.
            string path=key switch
            {
                "SlotSelectedGlow" => "Fx/SlotSelectedGlow",
                "Heal" => "Fx/Heal",
                "Souls" => "Fx/Souls",
                "Book" => "Fx/Book",
                "Beam" => "Fx/Beam",
                "CodexOpen" or "CodexFlip" => key,
                _ when unit || key.StartsWith("Idle/",StringComparison.Ordinal) => key,
                _ => "Fx/"+key
            };
            if (_strips.TryGetValue(path,out var frames)) return frames;
            var tex=Resources.Load<Texture2D>("SiegeArt/"+path);
            if (!tex || tex.width%tex.height!=0 || unit && tex.width!=tex.height*4)
                throw new InvalidOperationException("Missing or malformed animation strip: "+path);
            tex.filterMode=FilterMode.Point;
            int side=tex.height;
            frames=new Sprite[tex.width/side];
            for (int i=0;i<frames.Length;i++)
            {
                var rect=new Rect(i*side,0,side,side);
                frames[i]=Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                _sprites.Add(path+"/"+i,frames[i]);
            }
            _strips.Add(path,frames);
            return frames;
        }

        private readonly struct Flipbook
        {
            public readonly Image View;
            private readonly Sprite[] _frames;
            public Flipbook(Image view,Sprite[] frames)
            {
                View=view;
                _frames=frames;
                view.sprite=frames[0];
            }
            public void Sample(float t)
            {
                var frame=_frames[Mathf.Clamp((int)(t*_frames.Length),0,_frames.Length-1)];
                if (View.sprite!=frame) View.sprite=frame;
            }
            public void Loop(float phase) => Sample(phase-Mathf.Floor(phase));
        }

        private Flipbook ClipAt(RectTransform parent,string key,float x,float y,float side,string tint="#FFFFFF")
        {
            var rect=Pic(parent,null,x,y,side,side,tint);
            rect.name=key;
            return new Flipbook(rect.GetComponent<Image>(),Strip(key));
        }

        private static void Opacity(Image image,float alpha)
        {
            var col=image.color;
            col.a=Mathf.Clamp01(alpha);
            image.color=col;
        }

        private Image Halo(RectTransform parent,float x,float y,float w,float h,string tint)
        {
            if (!_glow)
            {
                const int side=64;
                var tex=new Texture2D(side,side,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
                for (int j=0;j<side;j++)
                for (int i=0;i<side;i++)
                {
                    float d=new Vector2(i-31.5f,j-31.5f).magnitude/32;
                    float a=Mathf.Clamp01(1-d);
                    tex.SetPixel(i,j,new Color(1,1,1,a*a));
                }
                tex.Apply(false,true);
                _glow=Sprite.Create(tex,new Rect(0,0,side,side),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            var glow=Pic(parent,null,x,y,w,h,tint).GetComponent<Image>();
            glow.name="Light";
            glow.sprite=_glow;
            return glow;
        }

        private static Vector2 CanvasPoint(Vector2 pt) => new Vector2(pt.x-800,450-pt.y);
    }
}
