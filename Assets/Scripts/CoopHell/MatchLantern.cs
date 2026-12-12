using System;
using System.Collections.Generic;
using static System.Math;

namespace CoopHell
{
    public sealed partial class Match
    {
        public sealed class Core
        {
            public Point At, Target;
            public double Speed;
            public bool Lit, Cut;
            public double? LitAt, CutAt, MissAt;
        }
        public sealed class LanternState
        {
            public List<Core> Cores = new List<Core>(2);
            public bool On;
            public Point Direction = new Point(0,-1);
            public double Cool;
        }
        public LanternState Lantern { get; private set; }
        Point Roam(){return new Point(200+random.Next()*560,220+random.Next()*115);}
        void LayoutCores()
        {
            Lantern.Cores.Clear();
            for(int i=0;i<(Complete>=2?2:1);i++)
                Lantern.Cores.Add(new Core{At=Roam(),Target=Roam(),Speed=Complete==0?55:Complete==1?95:70});
        }
        Core NearestCore(Seat a,bool litFirst)
        {
            Core best=null;double distance=double.MaxValue;
            foreach(var c in Lantern.Cores)
            {
                if(c.Cut)continue;
                double d=Point.Distance(c.At,Position(a))+(litFirst&&!c.Lit?1000:0);
                if(d<distance){distance=d;best=c;}
            }
            return best;
        }
        static double ArcCos(double c){return Acos(Limit(c,-1,1));}
        void AimBeam(double dt)
        {
            var f=Forward(Second);Point? best=null;
            double score=1.3;
            foreach(var c in Lantern.Cores)
            {
                if(c.Cut)continue;
                var v=c.At-Position(Second);
                double angle=ArcCos(Point.Dot(v.Normal,f));
                if(v.Length<=300&&angle<score){best=v.Normal;score=angle;}
            }
            if(!best.HasValue&&!Second.Moving&&(Abs(Second.LookX)>.2||Abs(Second.LookY)>.2))
            {
                Core c=NearestCore(Second,false);
                if(c!=null&&Point.Distance(c.At,Position(Second))<=300)best=(c.At-Position(Second)).Normal;
            }
            var goal=Second.Moving||!best.HasValue?f:best.Value;
            double from=Atan2(Lantern.Direction.Y,Lantern.Direction.X);
            double turn=Atan2(goal.Y,goal.X)-from;
            double angleNow=from+Atan2(Sin(turn),Cos(turn))*(1-Exp(-dt*(Second.Moving?20:5)));
            Lantern.Direction=new Point(Cos(angleNow),Sin(angleNow));
        }
        void StepLantern(double dt,InputFrame p,InputFrame q,bool celebrating)
        {
            var l=Lantern;
            Walk(Second,celebrating?default:q,228*Sx,dt,190);
            l.On=!celebrating&&q.Held;
            if(l.On)AimBeam(dt);else l.Direction=Forward(Second);
            if(!celebrating&&q.Pressed)Emit("lanternBeam");
            Walk(First,celebrating?default:p,240*Fx,dt,190);
            foreach(var c in l.Cores)
            {
                if(c.Cut)continue;
                var v=c.At-Position(Second);double d=v.Length;
                bool was=c.Lit;
                c.Lit=l.On&&(d<=70||d<=300&&ArcCos(Point.Dot(v,l.Direction)/d)<=.5);
                if(!was&&c.Lit){c.LitAt=Elapsed;Emit("prismBounce");}
                if(c.Lit||celebrating)continue;
                var delta=c.Target-c.At;d=delta.Length;
                if(d<8){c.Target=Roam();continue;}
                c.At+=delta.Normal*Min(d,c.Speed*dt);
            }
            if(!p.Pressed||celebrating||Elapsed<l.Cool)return;
            l.Cool=Elapsed+.22*(1/Body.Action(0));
            var hit=NearestCore(First,true);
            if(hit==null||Point.Distance(Position(First),hit.At)>72){Emit("forgeMiss");return;}
            Look(First,hit.At-Position(First));
            if(!hit.Lit){hit.MissAt=Elapsed;Emit("forgeMiss");return;}
            hit.Cut=true;hit.CutAt=Elapsed;
            if(NearestCore(First,true)==null)Score();else Emit("rockBreak");
        }

        public sealed class WaterBolt
        {
            public double X,CoolUntil;
            public bool Hissed=true,Cut;
            public double? HotAt,CooledAt,CutAt;
            public bool Cold(double now){return CoolUntil>now;}
        }
        public sealed class SluiceState
        {
            public double[] Slots={250,480,710};
            public List<WaterBolt> Bolts = new List<WaterBolt>(3);
            public double Charge,CoolSlash,CoolSplash;
        }
        public SluiceState Sluice { get; private set; }
        void LayoutBolts()
        {
            Sluice.Bolts.Clear();
            for(int i=0;i<=Min(2,Complete);i++)Sluice.Bolts.Add(new WaterBolt{X=Sluice.Slots[i]});
        }
        void Chill(WaterBolt bolt)
        {
            bolt.CoolUntil=Elapsed+5;bolt.CooledAt=Elapsed;bolt.Hissed=false;Emit("quenchSteam");
        }
        void StepSluice(double dt,InputFrame p,InputFrame q,bool celebrating)
        {
            var s=Sluice;
            foreach(var b in s.Bolts)if(!b.Cut&&!b.Hissed&&!b.Cold(Elapsed)){b.Hissed=true;Emit("quenchSteam");}
            p.Y=q.Y=0;
            Walk(First,celebrating?default:p,238*Fx,dt,205,250);
            First.Y=Max(215,First.Y-150*dt);
            Walk(Second,celebrating?default:q,232*Sx,dt,360);
            WaterBolt above=null,hit=null;
            foreach(var b in s.Bolts)if(!b.Cut)
            {
                if(Abs(b.X-Second.X)<=60)above=b;
                if(Hypot(b.X-First.X,182-First.Y)<=72)hit=b;
            }
            if(!celebrating&&forms[1]=="lantern")
            {
                if(q.Held&&above!=null&&!above.Cold(Elapsed))
                {
                    Look(Second,new Point(0,-1));s.Charge=Min(1,s.Charge+dt/.6*Body.Action(1));
                    if(s.Charge>=1){Chill(above);s.Charge=0;}
                }
                else s.Charge=Max(0,s.Charge-dt*2);
                if(q.Pressed&&above==null)Emit("forgeMiss");
            }
            else if(!celebrating&&q.Pressed&&Elapsed>=s.CoolSplash)
            {
                s.CoolSplash=Elapsed+.45*(1/Body.Action(1));Look(Second,new Point(0,-1));
                if(above!=null)Chill(above);else Emit("quenchSteam");
            }
            if(!p.Pressed||celebrating||Elapsed<s.CoolSlash)return;
            s.CoolSlash=Elapsed+.24*(1/Body.Action(0));
            if(hit==null){Emit("forgeMiss");return;}
            Look(First,new Point(hit.X-First.X,182-First.Y));
            if(!hit.Cold(Elapsed)){hit.HotAt=Elapsed;First.Y=Min(250,First.Y+34);Emit("cartHit");return;}
            hit.Cut=true;hit.CutAt=Elapsed;
            foreach(var b in s.Bolts)if(!b.Cut){Emit("rockBreak");return;}
            Score();
        }
    }
}
