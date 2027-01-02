using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeFlash
    {
        // The original three high ranks of each suit, plus the wolf's second arc.
        internal bool IsSignature => _kind is "h7" or "h8" or "h9" or "c7" or "c8" or "c9" or
            "d7" or "d8" or "d9" or "s7" or "s8" or "s9" or "chain";

        internal bool Covers(Vector2 point) =>
            (_b-new Vector2(point.x-800,450-point.y)).sqrMagnitude<64*64;

        // Two mint fletchings launch from the ally and take on the skill colour near
        // the recipient. Self casts get an inward pulse instead of a zero-length trail.
        private void DrawSource(VertexHelper mesh,float t,Color ink)
        {
            if (t>=.55f || _kind=="chain") return;
            float phase=Mathf.Clamp01(t*2.35f);
            float alpha=Mathf.Clamp01((.55f-t)*6);
            var mint=new Color(.39f,1,.79f,alpha);
            var pearl=new Color(1,1,.85f,alpha);
            var edge=new Color(.08f,.11f,.18f,alpha);
            var delta=_b-_a;
            float distance=delta.magnitude;
            if (distance<54)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var root=_a+new Vector2(side*(38-14*phase),-13+phase*18);
                    var tip=root+new Vector2(-side*8,17);
                    Facet(mesh,root,tip,12,edge,edge);
                    Facet(mesh,root,tip,7,mint,pearl);
                }
                return;
            }
            var axis=delta/distance;
            var cross=Vector2.Perpendicular(axis);
            var lead=_a+axis*Mathf.Lerp(20,distance-12,phase*(2-phase));
            var hue=Color.Lerp(mint,Fade(ink,alpha),phase);
            for (int side=-1;side<=1;side+=2)
            {
                var tail=lead-axis*18+cross*(side*11);
                Facet(mesh,tail,lead,12,edge,edge);
                Facet(mesh,tail,lead,7,hue,pearl);
                Pixel(mesh,tail-axis*7,5,mint);
            }
            Pixel(mesh,lead,6,pearl);
        }

        private void DrawSignature(VertexHelper mesh,float t,Color ink)
        {
            // All strokes use the same graphic and material. No child objects per spark.
            float spread=1-(1-t)*(1-t);
            float snap=Mathf.Min(1,t*5);
            float decay=1-t;
            float burst=Mathf.Clamp01((t-.12f)*2.8f);
            var light=new Color(1,.98f,.82f,ink.a);
            var glow=Fade(ink,.34f);
            var shadow=new Color(.14f,.065f,.19f,ink.a*.8f);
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
                Facet(mesh,p,q,width+5,shadow,ink);
                Facet(mesh,p,q,width,ink,light);
                Facet(mesh,Vector2.Lerp(p,q,.27f),q,width*.39f,light,light);
            }
            void Spark(Vector2 point,float size) => Glint(mesh,point,size*(1-t*t),ink,light);
            void Motes(Vector2 center,int count,float reach,float lift)
            {
                for (int i=0;i<count;i++)
                {
                    var dir=Axis(i*(2*Mathf.PI/count)+.28f);
                    var p=center+dir*(reach*spread*(i%2==0 ? 1 : .73f));
                    p.y+=lift*t-23*t*t;
                    Pixel(mesh,p,(i%3==0 ? 8 : 5)*decay,i%2==0 ? light : ink);
                }
            }

            switch (_kind)
            {
                case "h7": // The hound's two jaws snap inward, then recoil.
                    float gap=35-34*snap+16*t*t;
                    for (int side=-1;side<=1;side+=2)
                    {
                        var back=_b+new Vector2(-51,side*(gap+20));
                        for (int j=-1;j<=1;j++)
                        {
                            var tip=_b+new Vector2(27*j+side*5,side*(gap+(j==0 ? 12 : 0)));
                            var root=tip+new Vector2(-9,side*(j==0 ? 35 : 38));
                            Flare(back,root,6);
                            Shard(root+Vector2.up*side*6,tip,19);
                            back=root;
                        }
                        Flare(back,_b+new Vector2(42,side*(gap+21)),6);
                    }
                    if (burst>0) Motes(_b,10,90,16);
                    break;
                case "h8":
                case "chain": // The second fork starts at the original victim.
                    var normal=Vector2.Perpendicular((_b-_a).normalized);
                    var last=_a;
                    for (int i=1;i<=8;i++)
                    {
                        var next=Vector2.Lerp(_a,_b,i/8f);
                        if (i!=8) next+=normal*((i%2==0 ? 1 : -1)*(8+5*Mathf.Sin(i*3.2f+19*t)));
                        Flare(last,next,9-6*t);
                        if (i==3 || i==6)
                        {
                            var fork=next+normal*(i==3 ? 22 : -22);
                            Line(next,fork,4,ink);
                            Facet(mesh,fork,fork+(_b-_a)*.14f,5,ink,light);
                        }
                        last=next;
                    }
                    Spark(_b,19+9*(1-snap));
                    Motes(_b,6,59,20);
                    if (_kind=="h8") Spark(_a,15);
                    break;
                case "h9": // Concentric shock fronts around the white beast's prey.
                    for (int i=0;i<3;i++)
                    {
                        float radius=12+48*spread+i*18;
                        Halo(mesh,_b,radius,.68f,9-i*2,Fade(ink,.86f-.18f*i));
                        if (i==0) Halo(mesh,_b,radius-5,.68f,3,light);
                    }
                    for (int i=0;i<8;i++)
                    {
                        var axis=Axis((i+.5f)*Mathf.PI*.25f);
                        axis.y*=.68f;
                        var root=_b+axis*(44+48*spread);
                        Facet(mesh,root,root+axis*(22*decay),11,ink,light);
                    }
                    Motes(_b,10,108,25);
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
                        Shard(tip-axis*9,tip+axis*(9+11*burst),8);
                        for (int j=-1;j<=1;j+=2)
                            Line(tip-axis*6,tip-axis*16+Vector2.Perpendicular(axis)*j*9,4,light);
                    }
                    break;
                case "c8": // Blood motes converge on the reaper itself.
                    for (int i=0;i<6;i++)
                    {
                        var axis=Axis(i*Mathf.PI/3+spread);
                        float r=69-57*spread;
                        var p=_b+axis*r;
                        var outer=p+axis*20+Vector2.Perpendicular(axis)*11;
                        Shard(outer,p,12);
                        Facet(mesh,outer+Vector2.Perpendicular(axis)*19,outer,6,glow,ink);
                        Pixel(mesh,p-axis*9,6*decay,light);
                    }
                    Halo(mesh,_b+Vector2.down*21,58-37*spread,.39f,6,Fade(ink,.8f));
                    Spark(_b+Vector2.up*(27+22*spread),16);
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
                            Line(prev,point,10,glow);
                            Line(prev,point,4,side<0 ? ink : light);
                            if (Mathf.Abs(u-spread)<.05f) Spark(point,9);
                            prev=point;
                        }
                    }
                    Halo(mesh,_b,24+12*spread,.9f,4,ink);
                    Spark(_b+Vector2.up*(20+34*spread),18);
                    Motes(_b,6,48,64);
                    break;
                case "d7": // Cracked rock below the victim.
                    var floor=_b+Vector2.down*20;
                    for (int i=0;i<7;i++)
                    {
                        var axis=Axis(i*Mathf.PI*2/7);
                        axis.y*=.46f;
                        var bend=floor+axis*(20+12*spread)+Vector2.right*6;
                        Flare(floor,bend,7);
                        var fissure=floor+axis*(46+30*spread);
                        Facet(mesh,bend,fissure,9,ink,light);
                        var chip=fissure+Vector2.up*(18+118*t-144*t*t);
                        Facet(mesh,chip-axis*8,chip+axis*8,11,shadow,ink);
                    }
                    for (int i=-1;i<=1;i++)
                    {
                        var start=floor+Vector2.right*i*33;
                        Shard(start,start+new Vector2(i*11,(i==0 ? 62 : 39)*(.42f+.58f*snap)),23);
                    }
                    break;
                case "d8":
                    Halo(mesh,_b+Vector2.down*18,20+60*spread,.4f,9*decay,ink);
                    for (int i=0;i<9;i++)
                    {
                        var axis=Axis(i*Mathf.PI*2/9);
                        var end=_b+axis*(18+65*spread)+Vector2.up*(98*t-121*t*t);
                        var trail=axis*27+Vector2.up*(14-32*t);
                        Facet(mesh,end-trail*1.85f,end,15,glow,ink);
                        Shard(end-trail*.7f,end+axis*6,i%2==0 ? 17 : 11);
                        Pixel(mesh,end-trail+Vector2.Perpendicular(axis)*11,7*decay,light);
                    }
                    break;
                case "d9": // A golden crown sends a healing pulse along the ground.
                    var ground=_b+Vector2.down*24;
                    Halo(mesh,ground,36+113*spread,.32f,10,ink);
                    Halo(mesh,ground,28+113*spread,.32f,4,light);
                    for (int i=-2;i<=2;i++)
                    {
                        var crest=_b+new Vector2(i*(25+28*spread),36+23*t-13*Mathf.Abs(i));
                        Facet(mesh,crest-Vector2.up*57,crest,15,Fade(ink,.05f),ink);
                        Spark(crest,i==0 ? 21 : 14);
                    }
                    Motes(_b,8,102,64);
                    break;
                case "s7": // A hot red jet ends in a rising wall of fire.
                    Flare(Vector2.Lerp(_a,_b,.12f+t*t*.7f),_b,14);
                    for (int i=-3;i<=3;i++)
                    {
                        var root=_b+new Vector2(i*(12+6*spread),-27+18*t);
                        var tip=root+new Vector2(10+9*Mathf.Sin(i+10*t),75-14*Mathf.Abs(i)+16*spread);
                        Facet(mesh,root-Vector2.up*8,tip,33,glow,ink);
                        Facet(mesh,root,tip,22,ink,light);
                        Facet(mesh,root+Vector2.up*6,Vector2.Lerp(root,tip,.65f),10,light,ink);
                        Pixel(mesh,tip+new Vector2(-6,6+24*t),7*decay,light);
                    }
                    break;
                case "s8": // A tapered blade sweeps up and across the selected enemy.
                    Vector2 Cut(float u) => _b+new Vector2((u-.5f)*164,(u-.5f)*114+Mathf.Sin(u*Mathf.PI)*19);
                    float reach=.46f+.54f*snap;
                    for (int i=0;i<12;i++)
                    {
                        float u=reach/12;
                        float thick=Mathf.Sin((i+.5f)*Mathf.PI/12);
                        var offset=Vector2.down*(thick*(8+17*spread));
                        Line(Cut(i*u)+offset,Cut((i+1)*u)+offset,thick*9,glow);
                        Flare(Cut(i*u),Cut((i+1)*u),2+14*thick*decay);
                        if (i%3==1) Pixel(mesh,Cut(i*u)-offset,6*decay,ink);
                    }
                    Spark(Cut(reach),17);
                    break;
                case "s9": // The lord's crimson seal closes around the weakest enemy.
                    float seal=49-15*snap+13*t;
                    Halo(mesh,_b,seal,1,7,ink);
                    Halo(mesh,_b,seal+9+14*burst,1,4,glow);
                    for (int i=0;i<4;i++)
                    {
                        var axis=Axis(i*Mathf.PI*.5f+.5f*(1-snap));
                        var p=_b+axis*(seal-6);
                        Line(p,_b+Vector2.Perpendicular(axis)*(seal-6),3,light);
                        Shard(p+axis*32,p,14);
                        var rune=_b+Axis((i+.5f)*Mathf.PI*.5f+spread)*(seal+18);
                        Spark(rune,10);
                    }
                    var blade=_b+Vector2.down*(12+30*snap);
                    Flare(_b+Vector2.up*69,blade,10);
                    Shard(_b+Vector2.up*55,blade,16);
                    if (burst>0) Motes(_b,8,102,3);
                    break;
            }
            DrawSource(mesh,t,ink);
            // An hourglass marks the primary target of a delayed attack.
            if (_kind is "h9" or "c7" or "d7")
            {
                var clock=_b+new Vector2(19,48);
                var sand=new Color(1,.92f,.52f,ink.a);
                for(int side=-1;side<=1;side+=2)
                {
                    var end=clock+Vector2.up*(side*12);
                    Line(end-Vector2.right*13,end+Vector2.right*13,9,shadow);
                    Line(end-Vector2.right*11,end+Vector2.right*11,5,sand);
                    var diagonal=new Vector2(8*side,10);
                    Line(clock-diagonal,clock+diagonal,8,shadow);
                    Line(clock-diagonal,clock+diagonal,4,light);
                }
            }
        }
    }
}
