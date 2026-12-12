using System;
using System.Collections.Generic;
using static System.Math;

namespace CoopHell
{
    public sealed partial class Match
    {
        public sealed class SledState
        {
            public double Heading,DazedUntil,RouteAt,Cool;
            public int Next,HazardDirection;
            public double? HazardY,BumpAt,BrakeAt,GustAt;
            public bool Flip,Thrusting,Braking;
            public Point At,Velocity;
            public readonly List<Point> Pillars=new List<Point>(2), Rings=new List<Point>(2), Route=new List<Point>();
            internal readonly int[] Previous=new int[35*15],Queue=new int[35*15];
            internal readonly List<Point> Cells=new List<Point>();
            public double X(double x){return Flip?960-x:x;}
            public Point Target
            {
                get
                {
                    for(int i=1;i<Route.Count;i++)if(Point.Distance(At,Route[i])>26)return Route[i];
                    return Next<Rings.Count?Rings[Next]:At;
                }
            }
        }
        public SledState Sled {get;private set;}
        static double Wrap(double angle){return Atan2(Sin(angle),Cos(angle));}
        void PlacePassengers()
        {
            var s=Sled;var v=new Point(Cos(s.Heading),Sin(s.Heading));
            Move(First,s.At+v*12);Move(Second,s.At-v*14);Look(First,v);Look(Second,v);
        }
        void LayoutSled()
        {
            var s=Sled;
            s.HazardY=null;s.Pillars.Clear();s.Rings.Clear();s.Route.Clear();s.Next=0;s.RouteAt=-1;
            if(Complete==0)s.Rings.Add(new Point(s.X(650),270));
            else if(Complete==1)
            {
                s.Rings.Add(new Point(s.X(300),250));s.Rings.Add(new Point(s.X(640),415));
                s.Pillars.Add(new Point(s.X(478),262));s.Pillars.Add(new Point(s.X(470),348));
            }
            else
            {
                s.Rings.Add(new Point(s.X(300),248));
                s.HazardY=205+random.Next()*230;s.HazardDirection=random.Next()<.5?-1:1;
            }
            s.At=new Point(s.X(250),420);s.Heading=-PI/2;s.Velocity=default;
            s.DazedUntil=0;s.Braking=s.Thrusting=false;
            PlacePassengers();RefreshSledRoute();
        }

        // 20-pixel grid and eight neighbours. Production hints and steering use the same line-of-sight shortcut.
        static Point Cell(int k){return new Point(140+(k%35)*20,170+k/35*20);}
        bool FreeCell(int index)
        {
            var center=Cell(index);
            foreach(var p in Sled.Pillars)if(Point.Distance(center,p)<68)return false;
            return true;
        }
        int NearestCell(Point x)
        {
            int best=-1;double distance=double.PositiveInfinity;
            for(int i=0;i<35*15;i++)
            {
                if(!FreeCell(i))continue;
                double d=Point.Distance(Cell(i),x);
                if(d<distance){distance=d;best=i;}
            }
            return best;
        }
        bool ClearPath(Point a,Point b)
        {
            foreach(var p in Sled.Pillars)if(SegmentDistance(p,a,b)<68)return false;
            return true;
        }
        void RefreshSledRoute()
        {
            var s=Sled;
            if(s.Next>=s.Rings.Count||s.Route.Count>0&&Elapsed-s.RouteAt<=.2)return;
            Point start=s.At,goal=s.Rings[s.Next];
            s.RouteAt=Elapsed;s.Route.Clear();s.Route.Add(start);
            if(ClearPath(start,goal)){s.Route.Add(goal);return;}
            int a=NearestCell(start),b=NearestCell(goal);
            if(a<0||b<0){s.Route.Add(goal);return;}
            var prev=s.Previous;var queue=s.Queue;
            for(int i=0;i<prev.Length;i++)prev[i]=-2;
            prev[a]=-1;queue[0]=a;int count=1;
            for(int j=0;j<count&&prev[b]==-2;j++)
            {
                int k=queue[j],x=k%35,y=k/35;
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                {
                    int nx=x+dx,ny=y+dy;
                    if((dx==0&&dy==0)||nx<0||ny<0||nx>=35||ny>=15)continue;
                    int n=ny*35+nx;
                    if(prev[n]!=-2||!FreeCell(n))continue;
                    prev[n]=k;queue[count++]=n;
                }
            }
            if(prev[b]==-2){s.Route.Add(goal);return;}
            var cells=s.Cells;cells.Clear();cells.Add(goal);
            for(int k=b;k>=0;k=prev[k])cells.Add(Cell(k));
            cells.Add(start);cells.Reverse();
            for(int i=0;i<cells.Count-1;)
            {
                int j=cells.Count-1;
                while(j>i+1&&!ClearPath(cells[i],cells[j]))j--;
                s.Route.Add(cells[j]);i=j;
            }
        }
        void Daze()
        {
            Sled.DazedUntil=Elapsed+.6;Sled.BumpAt=Elapsed;Emit("shieldBlock");
        }
        void Rebound(double dt,Point normal,double over)
        {
            var s=Sled;
            double into=-Point.Dot(s.Velocity,normal);
            if(into<=0)return;
            double back=Min(dt,Max(0,over)/into);
            s.At-=s.Velocity*back;s.Velocity+=normal*(1.5*into);s.At+=s.Velocity*back;
            if(into>55)Daze();
        }
        static Point ImpactNormal(Point delta)
        {
            if(delta.X==0)delta.X=.01;
            return delta.Normal;
        }
        void StepSled(double dt,InputFrame p,InputFrame q,bool celebrating)
        {
            var s=Sled;
            bool live=!celebrating&&Elapsed>=s.DazedUntil;
            if(!celebrating)RefreshSledRoute();
            if(live&&Hypot(p.X,p.Y)>.3)
            {
                double request=Atan2(p.Y,p.X);
                Point dest=s.Target-s.At;
                double target=Atan2(dest.Y,dest.X);
                bool assist=s.Velocity.Length>20&&Abs(Wrap(target-request))<=PI/8+.001;
                double turn=Wrap((assist?target:request)-s.Heading);
                s.Heading=Wrap(s.Heading+Limit(turn,-3.4*dt,3.4*dt));
            }
            bool braking=!celebrating&&p.Held;
            if(braking&&!s.Braking){s.BrakeAt=Elapsed;Emit("cartBrake");}
            s.Braking=braking;
            Point d=new Point(Cos(s.Heading),Sin(s.Heading));
            double push=0;
            if(forms[1]!="wand")
            {
                bool on=live&&q.Held;
                if(on&&!s.Thrusting)Emit("formBellows");
                s.Thrusting=on;
                if(on)push=290*Body.Action(1)*dt;
            }
            else
            {
                s.Thrusting=false;
                if(live&&q.Pressed&&Elapsed>=s.Cool)
                {
                    s.Cool=Elapsed+.2*(1/Body.Action(1));push=88*Body.Action(1);s.GustAt=Elapsed;Emit("formWand");
                }
            }
            s.Velocity+=d*push;
            Point along=d*Point.Dot(s.Velocity,d);
            s.Velocity=(along+(s.Velocity-along)*Exp(-3.2*dt))*Exp(-(.7+(braking?5.5:0))*dt);
            double speed=s.Velocity.Length;
            if(speed>310)s.Velocity*=310/speed;
            s.At+=s.Velocity*dt;
            if(s.At.X<148)Rebound(dt,new Point(1,0),148-s.At.X);
            if(s.At.X>812)Rebound(dt,new Point(-1,0),s.At.X-812);
            if(s.At.Y<186)Rebound(dt,new Point(0,1),186-s.At.Y);
            if(s.At.Y>459)Rebound(dt,new Point(0,-1),s.At.Y-459);
            s.At=new Point(Limit(s.At.X,148,812),Limit(s.At.Y,186,459));
            foreach(var pillar in s.Pillars)
            {
                double dist=Point.Distance(s.At,pillar);
                if(dist>=54)continue;
                Rebound(dt,ImpactNormal(s.At-pillar),54-dist);
                if(Point.Distance(s.At,pillar)<54)s.At=pillar+ImpactNormal(s.At-pillar)*54;
            }
            if(s.HazardY.HasValue)
            {
                double y=s.HazardY.Value;
                if(!celebrating)
                {
                    y+=s.HazardDirection*125*dt;
                    if(y<205){y=205;s.HazardDirection=1;}
                    if(y>435){y=435;s.HazardDirection=-1;}
                    s.HazardY=y;
                }
                var h=new Point(480,y);
                if(Point.Distance(s.At,h)<52&&Elapsed>=s.DazedUntil)
                {
                    var n=ImpactNormal(s.At-h);
                    s.At=h+n*52;s.Velocity=n*170;Daze();
                }
            }
            if(!celebrating)
            {
                if(s.Next<s.Rings.Count&&Point.Distance(s.At,s.Rings[s.Next])<=38)
                {
                    s.Next++;s.Route.Clear();
                    if(s.Next>=s.Rings.Count)Score();else Emit("soulLatch");
                }
                RefreshSledRoute();
            }
            PlacePassengers();
        }
    }
}
