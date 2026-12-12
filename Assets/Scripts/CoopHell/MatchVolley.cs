using System;
using System.Collections.Generic;
using static System.Math;

namespace CoopHell
{
    public sealed partial class Match
    {
        public enum EyePhase { Closed, Warning, Fire, Down }
        public sealed class Turret
        {
            public int Wall,HP;
            public Point At;
            public double Since,Shot;
            public EyePhase Phase;
            public double? HitAt,DownAt;
        }
        public sealed class ShieldState
        {
            public readonly List<Turret> Turrets = new List<Turret>(2);
            public readonly double[] Stun = {0,0};
            public int Start, Active, Wall;
            public bool Up, Covering, Hidden, Turn, Perfect;
            public double? RaisedAt, TurnedAt;
            public double Cool,Raise;
            public Point Shelter;
            public Turret Eye { get {return Turrets[Active];} }
        }
        public ShieldState Volley {get;private set;}
        void LayoutTurrets()
        {
            var v=Volley;
            v.Turrets.Clear();v.Active=0;
            for(int i=0;i<(Complete>=2?2:1);i++)
            {
                int wall=(Complete==1||i==1)?-v.Start:v.Start;
                v.Turrets.Add(new Turret{Wall=wall,At=new Point(wall>0?838:122,305),HP=Complete<2?3:2,
                    Phase=EyePhase.Closed,Since=Elapsed-(i==0?1.7*.35:0)});
            }
            v.Shelter=Pocket();
        }
        Point Pocket()
        {
            return new Point(Limit(First.X-Volley.Eye.Wall*125,140,820),First.Y);
        }
        bool Sheltered()
        {
            var h=Pocket();
            return Abs(h.X-First.X)>=80&&Point.Distance(Position(Second),h)<=48&&Abs(First.X-Second.X)>=80;
        }
        bool Protected()
        {
            return Volley.Up&&!Volley.Turn&&Point.Dot((Volley.Eye.At-Position(First)).Normal,Forward(First))>=Cos(.7);
        }
        void Hurt(int i)
        {
            var v=Volley;
            if(Elapsed<v.Stun[i]){v.Stun[i]=Elapsed+.85;return;}
            Seat a=i==0?First:Second;
            Point delta=(v.Eye.At-Position(a)).Normal;
            a.X=Limit(a.X-delta.X*62,140,820);a.Y=Limit(a.Y-delta.Y*62,180,465);
            v.Stun[i]=Elapsed+.85;
            if(i==0){v.Raise=0;v.Up=v.Covering=v.Hidden=false;}
        }
        void AdvanceEye()
        {
            var v=Volley;
            for(int i=1;i<=v.Turrets.Count;i++)
            {
                int next=(v.Active+i)%v.Turrets.Count;
                if(v.Turrets[next].DownAt.HasValue)continue;
                v.Active=next;v.Eye.Phase=EyePhase.Closed;v.Eye.Since=Elapsed;return;
            }
        }
        void CycleEye()
        {
            var v=Volley;var eye=v.Eye;
            if(eye.DownAt.HasValue)return;
            double age=Elapsed-eye.Since;
            if(eye.Phase==EyePhase.Closed&&age>=1.7){eye.Phase=EyePhase.Warning;eye.Since=Elapsed;Emit("boltWarn");}
            else if(eye.Phase==EyePhase.Warning&&age>=1){eye.Phase=EyePhase.Fire;eye.Since=Elapsed;eye.Shot=-.4;}
            if(eye.Phase!=EyePhase.Fire)return;
            double live=Elapsed-eye.Since;
            if(live>=1.6){eye.Phase=EyePhase.Closed;eye.Since=Elapsed;AdvanceEye();return;}
            if(live-eye.Shot<.4-1e-9)return;
            eye.Shot=Floor(live/.4+1e-9)*.4;
            bool safe=Protected(),both=safe&&Sheltered();
            if(eye.Shot==0)
            {
                v.Perfect=both&&Max(v.RaisedAt??-9,v.TurnedAt??-9)>=Elapsed-.67;
                if(v.Perfect)Emit("prismBounce");
            }
            if(!safe)Hurt(0);
            if(!both)Hurt(1);
            Emit(both?"shieldBlock":"cartHit");
        }
        // Match the tilted playfield's elliptical player bodies, including the slide along a wall.
        bool WithinShield(double x,double y)
        {
            double u=(x-First.X)/60,w=(y-First.Y)/110;
            return u*u+w*w<1-1e-9;
        }
        bool Room()
        {
            double x=(Second.X-First.X)/60,y=(Second.Y-First.Y)/110,len=Hypot(x,y);
            if(len==0)len=1;
            x=First.X+x/len*60;y=First.Y+y/len*110;
            return x>=140&&x<=820&&y>=180&&y<=465;
        }
        void SeparateSeats()
        {
            if(!WithinShield(Second.X,Second.Y))return;
            double ux=(Second.X-First.X)/60,uy=(Second.Y-First.Y)/110,d=Hypot(ux,uy);
            if(d>.01){ux/=d;uy/=d;}else{ux=-Volley.Eye.Wall;uy=0;}
            double x=Limit(First.X+ux*60,140,820),y=Limit(First.Y+uy*110,180,465);
            if(!WithinShield(x,y)){Second.X=x;Second.Y=y;return;}
            double u=(y-First.Y)/110;
            double dx=Limit(First.X+(ux<0?-1:1)*60*Sqrt(Max(0,1-u*u)),140,820);
            if(!WithinShield(dx,y)){Second.X=dx;Second.Y=y;return;}
            u=(x-First.X)/60;
            double dy=Limit(First.Y+(uy<0?-1:1)*110*Sqrt(Max(0,1-u*u)),180,465);
            if(!WithinShield(x,dy)){Second.X=x;Second.Y=dy;return;}
            First.X=Limit(Second.X-ux*60,140,820);First.Y=Limit(Second.Y-uy*110,180,465);
        }
        void StepVolley(double dt,InputFrame p,InputFrame q,bool celebrating)
        {
            if(!celebrating)CycleEye();
            var v=Volley;var eye=v.Eye;
            bool dazed=Elapsed<v.Stun[0],shocked=Elapsed<v.Stun[1],raise=!celebrating&&!dazed&&p.Held,was=v.Up;
            if(!p.Held)v.Wall=0;
            if(celebrating||eye.Phase!=EyePhase.Fire)v.Perfect=false;
            v.Turn=false;v.Raise=Limit(v.Raise+(raise?dt/.14*Body.Action(0):-dt/.22),0,1);v.Up=v.Raise>.6;
            if(v.Up&&!was){v.RaisedAt=Elapsed;Emit("formShield");}
            if(raise)
            {
                var stick=new Point(p.X,p.Y);
                if(stick.Length>.05)Look(First,stick.Normal);
                if(!eye.DownAt.HasValue)
                {
                    var face=(eye.At-Position(First)).Normal;
                    if(v.Wall!=0&&v.Wall!=eye.Wall&&p.X*Sign(face.X)>.32)
                    {
                        v.TurnedAt=Elapsed;v.Wall=eye.Wall;Emit("formShield");
                    }
                    if(v.Wall==0)v.Wall=eye.Wall;
                    v.Turn=v.Wall!=eye.Wall;
                    if(!v.Turn&&(stick.Length<=.05||v.TurnedAt==Elapsed||Point.Dot(Forward(First),face)>=Cos(.62)))Look(First,face);
                }
                First.Moving=false;
            }
            int count=Max(1,(int)Ceiling(dt*240-1e-9));
            double speedA=225*Fx,speedB=236*Sx;
            for(int i=0;i<count;i++)
            {
                if(!raise)
                {
                    var before=Position(First);
                    Walk(First,celebrating||dazed?default:p,speedA,dt/count,180);
                    if(WithinShield(Second.X,Second.Y)&&!Room())Move(First,before);
                }
                Walk(Second,celebrating||shocked?default:q,speedB,dt/count,180);SeparateSeats();
            }
            v.Covering=Protected();v.Shelter=Pocket();v.Hidden=v.Covering&&Sheltered();
            if(!q.Pressed||celebrating||shocked||Elapsed<v.Cool)return;
            v.Cool=Elapsed+.22*(1/Body.Action(1));
            if(eye.DownAt.HasValue)return;
            Look(Second,eye.At-Position(Second));
            if(!v.Hidden||eye.Phase!=EyePhase.Fire){Emit("forgeMiss");return;}
            eye.HP=Max(0,eye.HP-(v.Perfect?2:1));eye.HitAt=Elapsed;
            if(v.Perfect){v.Perfect=false;Emit("rhythmHit");}
            if(eye.HP>0){Emit("cartBolt");return;}
            eye.DownAt=Elapsed;eye.Phase=EyePhase.Down;
            foreach(var t in v.Turrets)if(!t.DownAt.HasValue){Emit("rockBreak");AdvanceEye();return;}
            Score();
        }
    }
}
