using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeFlash
    {
        // The original three high ranks of each suit, plus the wolf's second arc.
        internal bool IsSignature => _kind is "h7" or "h8" or "h9" or "c7" or "c8" or "c9" or
            "d7" or "d8" or "d9" or "s7" or "s8" or "s9" or "chain";

        private void DrawSignature(VertexHelper mesh,float t,Color ink)
        {
            // All strokes use the same graphic and material. No child objects per spark.
            float spread=1-(1-t)*(1-t);
            float snap=Mathf.Min(1,t*5);
            var light=new Color(1,.98f,.82f,ink.a);
            var glow=ink;
            glow.a*=.34f;
            Vector2 Axis(float angle) => new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            void Line(Vector2 p,Vector2 q,float width,Color c) => Segment(mesh,p,q,width,c);
            void Flare(Vector2 p,Vector2 q,float width)
            {
                Line(p,q,width*1.8f,glow);
                Line(p,q,width,ink);
                Line(p,q,width*.38f,light);
            }
            void Shard(Vector2 p,Vector2 q,float width)
            {
                var m=Vector2.Lerp(p,q,.36f);
                Line(p,m,width*.8f,ink);
                Line(m,Vector2.Lerp(p,q,.77f),width,ink);
                Line(m,q,width*.45f,light);
            }
            void Ring(Vector2 at,float r,float flatten,float thickness,Color tint)
            {
                var prev=at+Vector2.right*r;
                for (int i=1;i<=20;i++)
                {
                    var delta=Axis(i*Mathf.PI*.1f)*r;
                    delta.y*=flatten;
                    Line(prev,at+delta,thickness,tint);
                    prev=at+delta;
                }
            }
            void Spark(Vector2 point,float size)
            {
                Line(point-Vector2.up*size,point+Vector2.up*size,5,ink);
                Line(point-Vector2.right*size,point+Vector2.right*size,5,ink);
                Line(point-Vector2.up*4,point+Vector2.up*4,4,light);
            }

            switch (_kind)
            {
                case "h7": // The hound's two jaws snap inward, then recoil.
                    float gap=28-26*snap+11*t;
                    for (int side=-1;side<=1;side+=2)
                    for (int j=-1;j<=1;j++)
                    {
                        var tip=_b+new Vector2(23*j+side*3,side*(gap+(j==0 ? 9 : 0)));
                        var root=tip+new Vector2(-12,side*(j==0 ? 21 : 35));
                        Line(root,Vector2.Lerp(root,tip,.48f),16,ink);
                        Shard(root,tip,10);
                    }
                    break;
                case "h8":
                case "chain": // The second fork starts at the original victim.
                    var normal=Vector2.Perpendicular((_b-_a).normalized);
                    var last=_a;
                    for (int i=1;i<=8;i++)
                    {
                        var next=Vector2.Lerp(_a,_b,i/8f);
                        if (i!=8) next+=normal*((i%2==0 ? 1 : -1)*(8+5*Mathf.Sin(i*3.2f+19*t)));
                        Flare(last,next,8-4*t);
                        last=next;
                    }
                    Spark(_b,14+8*(1-snap));
                    break;
                case "h9": // Concentric shock fronts around the white beast's prey.
                    for (int i=0;i<3;i++)
                    {
                        float radius=12+48*spread+i*18;
                        Ring(_b,radius,.68f,6-i,ink);
                        if (i==2) Ring(_b,radius-4,.68f,2,light);
                    }
                    break;
                case "c7": // Blue-green frost cone ending in a six-point crystal.
                    for (int i=-2;i<=2;i++)
                    {
                        var tip=_b+new Vector2(0,i*(9+6*t));
                        var origin=Vector2.Lerp(_a,tip,.1f+t*t*.74f);
                        Line(origin,tip,13,glow);
                        Shard(Vector2.Lerp(origin,tip,.2f),tip,5);
                    }
                    for (int i=0;i<6;i++)
                    {
                        var axis=Axis(i*Mathf.PI/3);
                        var tip=_b+axis*(24+23*spread);
                        Flare(_b+axis*7,tip,6);
                        for (int j=-1;j<=1;j+=2)
                            Line(tip-axis*6,tip-axis*16+Vector2.Perpendicular(axis)*j*9,4,light);
                    }
                    break;
                case "c8": // Blood motes converge on the reaper itself.
                    for (int i=0;i<6;i++)
                    {
                        var axis=Axis(i*Mathf.PI/3+spread);
                        float r=62-47*spread;
                        var p=_b+axis*r;
                        Shard(p,p+axis*19+Vector2.Perpendicular(axis)*8,10);
                    }
                    Spark(_b+Vector2.up*(27+22*spread),11);
                    break;
                case "c9": // Two threads sew the caster's light into a wounded ally.
                    for (int side=-1;side<=1;side+=2)
                    {
                        var prev=_a;
                        for (int i=1;i<=12;i++)
                        {
                            float u=i/12f;
                            var point=Vector2.Lerp(_a,_b,u)+Vector2.up*
                                (Mathf.Sin(u*Mathf.PI)*(23+side*Mathf.Sin(13*u-10*t)*11));
                            Line(prev,point,4,side<0 ? ink : light);
                            prev=point;
                        }
                    }
                    Ring(_b,24+12*spread,.9f,4,ink);
                    Spark(_b+Vector2.up*(20+34*spread),15);
                    break;
                case "d7": // Cracked rock below the victim.
                    var floor=_b+Vector2.down*20;
                    for (int i=0;i<7;i++)
                    {
                        var axis=Axis(i*Mathf.PI*2/7);
                        axis.y*=.46f;
                        var bend=floor+axis*(20+12*spread)+Vector2.right*6;
                        Flare(floor,bend,7);
                        Line(bend,floor+axis*(46+30*spread),4,ink);
                    }
                    for (int i=-1;i<=1;i++)
                    {
                        var start=floor+Vector2.right*i*33;
                        Shard(start,start+new Vector2(i*11,(i==0 ? 55 : 34)*(.52f+.48f*snap)),14);
                    }
                    break;
                case "d8":
                    for (int i=0;i<9;i++)
                    {
                        var axis=Axis(i*Mathf.PI*2/9);
                        var end=_b+axis*(34+42*spread)+Vector2.up*(30*spread-48*t*t);
                        Shard(end-axis*18,end,11);
                        Line(end-axis*31,end-axis*14,7,glow);
                    }
                    break;
                case "d9": // A golden crown sends a healing pulse along the ground.
                    Ring(_b+Vector2.down*24,36+113*spread,.32f,6,ink);
                    for (int i=-2;i<=2;i++)
                        Spark(_b+new Vector2(i*(25+28*spread),36+23*t-13*Mathf.Abs(i)),i==0 ? 15 : 10);
                    break;
                case "s7": // A hot red jet ends in a rising wall of fire.
                    Flare(Vector2.Lerp(_a,_b,.12f+t*t*.7f),_b,14);
                    for (int i=-3;i<=3;i++)
                    {
                        var root=_b+new Vector2(i*(12+6*spread),-27+18*t);
                        var tip=root+new Vector2(10+5*Mathf.Sin(i+10*t),72-13*Mathf.Abs(i)+14*spread);
                        Line(root,tip,21,glow);
                        Shard(root,tip,13);
                        Line(root+Vector2.up*6,Vector2.Lerp(root,tip,.56f),5,light);
                    }
                    break;
                case "s8": // A tapered blade sweeps up and across the selected enemy.
                    Vector2 Cut(float u) => _b+new Vector2((u-.5f)*144,(u-.5f)*108+Mathf.Sin(u*Mathf.PI)*19);
                    for (int i=0;i<12;i++)
                    {
                        float u=(.56f+.44f*snap)/12;
                        Flare(Cut(i*u),Cut((i+1)*u),2+10*Mathf.Sin((i+.5f)*Mathf.PI/12));
                    }
                    break;
                case "s9": // The lord's crimson seal closes around the weakest enemy.
                    float seal=49-15*snap+13*t;
                    Ring(_b,seal,1,5,ink);
                    for (int i=0;i<4;i++)
                    {
                        var axis=Axis(i*Mathf.PI*.5f);
                        var p=_b+axis*(seal-6);
                        Line(p,_b+Vector2.Perpendicular(axis)*(seal-6),3,light);
                        Shard(p+axis*26,p,9);
                    }
                    Flare(_b+Vector2.up*69,_b+Vector2.down*(12+30*snap),8);
                    break;
            }
        }
    }
}
