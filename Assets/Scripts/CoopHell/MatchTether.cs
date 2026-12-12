using System;
using System.Collections.Generic;
using static System.Math;

namespace CoopHell
{
    public sealed partial class Match
    {
        public sealed class Ghost
        {
            public Point At,Target;
            public bool Cursed,Snared;
            public double Fraction=.5,Angle;
            public int Spin;
            public double? SnaredAt,DeadAt,RespawnAt;
        }
        public sealed class TetherState
        {
            public readonly List<Ghost> Ghosts=new List<Ghost>(4);
            public Point Velocity;
            public int Need;
            public bool Taut;
            public double Grip=1,RecoverUntil,Cool;
            public double? TautAt,SlackAt,SnapAt;
        }
        public TetherState Rope { get;private set; }
        Point RoamGhost(){return new Point(255+random.Next()*450,215+random.Next()*170);}
        static Point AlongLoop(double angle){return new Point(480+105*Cos(angle),300+105*Sin(angle));}
        Point PickGhostSpot(Ghost except=null)
        {
            Point best=default;double score=double.NegativeInfinity;
            for(int i=0;i<24;i++)
            {
                var p=RoamGhost();
                double space=SegmentDistance(p,Position(First),Position(Second))-56;
                foreach(var ghost in Rope.Ghosts)if(!ghost.DeadAt.HasValue&&ghost!=except)
                    space=Min(space,Point.Distance(p,ghost.At)-80);
                if(space>=0)return p;
                if(space>score){score=space;best=p;}
            }
            return best;
        }
        void Loosen(double recover=0)
        {
            var r=Rope;
            if(r.Taut){r.Taut=false;r.SlackAt=Elapsed;}
            foreach(var o in r.Ghosts)if(o.Snared){o.Snared=false;o.Target=RoamGhost();}
            if(recover>0){r.RecoverUntil=Elapsed+recover;r.SnapAt=Elapsed;}
        }
        void LayoutTether()
        {
            var r=Rope;
            r.Need=Complete==0?1:2;
            Loosen();r.Ghosts.Clear();
            for(int i=0;i<r.Need+(Complete>=2?2:1);i++)
            {
                var o=new Ghost{Cursed=i>r.Need,Angle=random.Next()*PI*2,Spin=random.Next()<.5?-1:1};
                if(o.Cursed)o.At=AlongLoop(o.Angle);
                else{o.At=PickGhostSpot();o.Target=RoamGhost();}
                r.Ghosts.Add(o);
            }
        }
        void FloatGhost(Ghost o,double dt,bool celebrating,Point a,Point b)
        {
            if(o.DeadAt.HasValue)
            {
                if(o.RespawnAt.HasValue&&Elapsed>=o.RespawnAt.Value)
                {
                    o.At=PickGhostSpot();o.Target=RoamGhost();o.DeadAt=o.RespawnAt=null;o.Snared=false;
                }
                return;
            }
            if(o.Snared)o.At=a+(b-a)*o.Fraction;
            else if(o.Cursed)
            {
                o.Angle+=o.Spin*.42*dt;
                o.At+=(AlongLoop(o.Angle)-o.At)*(1-Exp(-dt*2.5));
            }
            else
            {
                var delta=o.Target-o.At;double d=delta.Length;
                if(d<8)o.Target=RoamGhost();
                else o.At+=delta.Normal*Min(d,(celebrating?10:24)*dt);
            }
            if(o.Snared||!Rope.Taut||celebrating||SegmentDistance(o.At,a,b)>26)return;
            Point axis=b-a;double len=Point.Dot(axis,axis);
            o.Fraction=Limit(Point.Dot(o.At-a,axis)/(len==0?1:len),0,1);
            o.Snared=true;o.SnaredAt=Elapsed;Emit(o.Cursed?"boltWarn":"pinLock");
        }
        void StepTether(double dt,InputFrame p,InputFrame q,bool celebrating)
        {
            var r=Rope;bool fuse=forms[0]=="barrel";
            bool pulling=!celebrating&&p.Held&&Elapsed>=r.RecoverUntil&&r.Grip>0;
            if(pulling&&!r.Taut){r.Taut=true;r.TautAt=Elapsed;Emit(fuse?"formBarrel":"formRope");}
            else if(!pulling&&r.Taut)Loosen();
            if(r.Taut)
            {
                r.Grip=Max(0,r.Grip-dt/(3.2*Body.Action(0)));
                if(r.Grip==0){Loosen(1.1);Emit("cartSwitch");}
            }
            else r.Grip=Min(1,r.Grip+dt/1.1);
            double slow=r.Taut?.55:1;
            InputFrame input=celebrating?default:p;
            if(fuse)Walk(First,Drift(ref r.Velocity,input,dt),205*slow*Fx,dt,180,aim:false);
            else Walk(First,input,226*slow*Fx,dt,180);
            if(r.Taut&&!First.Moving)Look(First,Position(Second)-Position(First));
            Walk(Second,celebrating?default:q,232*Sx,dt,180);
            Point a=Position(First),b=Position(Second);
            foreach(var o in r.Ghosts)FloatGhost(o,dt,celebrating,a,b);
            if(!q.Pressed||celebrating||Elapsed<r.Cool)return;
            r.Cool=Elapsed+.45*(1/Body.Action(1));Look(Second,a-b);
            if(!r.Taut){Emit("forgeMiss");return;}
            int caught=0;
            foreach(var o in r.Ghosts)if(o.Snared&&!o.DeadAt.HasValue)
            {
                if(o.Cursed)
                {
                    Loosen(1.4);
                    foreach(var flee in r.Ghosts)if(!flee.DeadAt.HasValue&&!flee.Cursed)
                    {
                        flee.At=PickGhostSpot(flee);flee.Target=RoamGhost();
                    }
                    Emit("wardBreak");return;
                }
                caught++;
            }
            if(caught==0){Emit("forgeMiss");return;}
            foreach(var o in r.Ghosts)if(o.Snared&&!o.Cursed&&!o.DeadAt.HasValue)
            {
                o.Snared=false;o.DeadAt=Elapsed;o.RespawnAt=Elapsed+1.6;
            }
            Loosen();
            if(caught>=r.Need)Score();else Emit("ghostTag");
        }
    }
}
