using System;
using System.Collections.Generic;
using static System.Math;

namespace CoopHell
{
    public sealed partial class Match
    {
        static InputFrame Drift(ref Point velocity,InputFrame input,double dt)
        {
            Point stick=new Point(input.X,input.Y);
            velocity+=(stick-velocity)*(1-Exp(-dt*4));
            if(input.X==0&&input.Y==0&&velocity.Length<.03)velocity=default;
            input.X=velocity.X;input.Y=velocity.Y;return input;
        }
        public sealed class SlidingGuard
        {
            public double X,Left,Right,Speed;
            public int Direction;
            public double? HitAt;
        }
        public sealed class BarrelState
        {
            public readonly int[] Order={0,1,2};
            public readonly bool[] Broken=new bool[3];
            public bool Lit,Rolling;
            public int Target;
            public Point WalkVelocity,Velocity,Aim=new Point(0,-1);
            public double Cool,Charge;
            public double? LitAt,LaunchedAt,BonkAt,SnuffAt;
            public SlidingGuard Guard;
            internal double Lag;
            public double Gate { get{return 250+230*Target;} }
        }
        public BarrelState Barrel { get;private set; }
        const double Grid=1.0/240;
        void LayoutBarrel()
        {
            var b=Barrel;
            b.Target=b.Order[Min(2,Complete)];
            b.Guard=Complete==0?null:new SlidingGuard{X=b.Gate,Left=Max(200,b.Gate-170),Right=Min(760,b.Gate+170),
                Direction=random.Next()<.5?-1:1,Speed=Complete>1?150:105};
        }
        void ChargeBarrel(double dt,InputFrame input)
        {
            var b=Barrel;
            if(b.Charge==0)b.Aim=Forward(First);
            var d=new Point(input.X,input.Y);
            if(d.Length>.05)b.Aim=d.Normal;
            var toward=new Point(b.Gate-First.X,190-First.Y).Normal;
            if(Point.Dot(toward,b.Aim)>=Cos(PI/8+.006))b.Aim=toward;
            b.Charge=Min(1,b.Charge+dt/.6*Body.Action(0));
            b.WalkVelocity=default;Look(First,b.Aim);First.Moving=false;
        }
        void LaunchBarrel()
        {
            var b=Barrel;
            double speed=(430+330*b.Charge)*(.92+.08*Body.Action(0));
            b.Velocity=b.Aim*speed;b.Rolling=true;b.Charge=0;b.LaunchedAt=Elapsed;
            b.WalkVelocity=default;Look(First,b.Aim);Emit("cartDepart");
        }
        void Snuff()
        {
            if(!Barrel.Lit)return;
            Barrel.Lit=false;Barrel.SnuffAt=Elapsed;
        }
        void BarrelContact(Point normal,double over,double keep=.55)
        {
            var b=Barrel;
            double into=-Point.Dot(b.Velocity,normal);
            if(into>0)
            {
                double back=Min(Grid,Max(0,over)/into);
                Move(First,Position(First)-b.Velocity*back);
                b.Velocity=(b.Velocity+normal*(2*into))*keep;
                Move(First,Position(First)+b.Velocity*back);
            }
            if(keep==.55&&b.Lit){Snuff();Emit("quenchSteam");}
        }
        void RollBarrel()
        {
            var b=Barrel;var a=First;var guard=b.Guard;
            double speed=b.Velocity.Length,next=Max(0,speed-150*Grid);
            if(next<24){b.Velocity=default;b.Rolling=false;return;}
            b.Velocity*=next/speed;Move(a,Position(a)+b.Velocity*Grid);Look(a,b.Velocity);a.Moving=true;
            if(guard!=null&&Abs(a.X-guard.X)<72&&Abs(a.Y-265)<32)
            {
                int dir=b.Velocity.Y<0?1:-1;
                BarrelContact(new Point(0,dir),dir*(265+dir*32-a.Y),.45);
                guard.HitAt=Elapsed;Snuff();Emit("shieldBlock");
            }
            if(a.X<140)BarrelContact(new Point(1,0),140-a.X);
            if(a.X>820)BarrelContact(new Point(-1,0),a.X-820);
            if(a.Y>465)BarrelContact(new Point(0,-1),a.Y-465);
            a.X=Limit(a.X,140,820);a.Y=Min(a.Y,465);
            if(a.Y-20>170)return;
            bool hit=!b.Broken[b.Target]&&Abs(a.X-b.Gate)<=62;
            if(hit&&b.Lit&&Flash==0&&!Done.HasValue)
            {
                a.Y=190;b.Broken[b.Target]=true;b.Lit=false;
                b.Velocity=new Point((a.X-b.Gate)*2,300);Score();return;
            }
            if(hit){b.BonkAt=Elapsed;Emit("forgeMiss");}
            else if(b.Lit){Snuff();Emit("quenchSteam");}
            else Emit("cartHit");
            BarrelContact(new Point(0,1),190-a.Y,.42);a.Y=Max(a.Y,190);
        }
        void StepBarrel(double dt,InputFrame p,InputFrame q,bool celebrating)
        {
            var b=Barrel;var g=b.Guard;
            if(!b.Rolling)
            {
                bool north=g!=null&&First.Y<296.5;
                if(!celebrating&&p.Held&&!north)ChargeBarrel(dt,p);
                else if(releaseFirst&&!celebrating&&b.Charge>0)LaunchBarrel();
                else
                {
                    b.Charge=0;
                    Walk(First,Drift(ref b.WalkVelocity,celebrating?default:p,dt),210*Fx,dt,200,aim:false);
                    if(!north&&g!=null&&First.Y<297){First.Y=297;b.WalkVelocity.Y=Max(0,b.WalkVelocity.Y);}
                    b.Aim=Forward(First);
                }
            }
            Walk(Second,celebrating?default:q,232*Sx,dt,200);
            if(q.Pressed&&!celebrating&&Elapsed>=b.Cool)
            {
                b.Cool=Elapsed+.3*(1/Body.Action(1));
                if(!b.Lit&&Point.Distance(Position(First),Position(Second))>95)Emit("forgeMiss");
                else if(!b.Lit)
                {
                    b.Lit=true;b.LitAt=Elapsed;Look(Second,Position(First)-Position(Second));Emit("spell");Emit("cartBolt");
                }
            }
            for(b.Lag+=dt;b.Lag>=Grid-1e-9;b.Lag-=Grid)
            {
                if(g!=null&&!celebrating)
                {
                    g.X+=g.Speed*g.Direction*Grid;
                    if(g.X<g.Left){g.X=g.Left;g.Direction=1;}
                    if(g.X>g.Right){g.X=g.Right;g.Direction=-1;}
                }
                if(b.Rolling)RollBarrel();
            }
        }
    }
}
