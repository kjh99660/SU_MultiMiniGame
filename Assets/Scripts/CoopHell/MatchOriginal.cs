using System;
using System.Collections.Generic;
using static System.Math;

namespace CoopHell
{
    public sealed partial class Match
    {
        // The 960 x 540 logical space is also used for the board inside the rotating boss room.
        // Direction keys set a full vector. Very small stick movements aim in place.
        public struct Point
        {
            public double X,Y;
            public Point(double x,double y){X=x;Y=y;}
            public double Length { get { return Hypot(X,Y); } }
            public Point Normal { get { double size=Length; return size>0?new Point(X/size,Y/size):this; } }
            public static Point operator +(Point a,Point b){return new Point(a.X+b.X,a.Y+b.Y);}
            public static Point operator -(Point a,Point b){return new Point(a.X-b.X,a.Y-b.Y);}
            public static Point operator *(Point a,double n){return new Point(a.X*n,a.Y*n);}
            public static double Dot(Point a,Point b){return a.X*b.X+a.Y*b.Y;}
            public static double Distance(Point a,Point b){return (a-b).Length;}
        }
        static Point Position(Seat a){return new Point(a.X,a.Y);}
        static Point Forward(Seat a){return new Point(a.LookX,a.LookY).Normal;}
        static void Look(Seat a,Point v){a.LookX=v.X;a.LookY=v.Y;}
        static void Move(Seat a,Point v){a.X=v.X;a.Y=v.Y;}
        static double Hypot(double x,double y)
        {
            double m=Max(Abs(x),Abs(y));
            return m==0?0:m*Sqrt((x/m)*(x/m)+(y/m)*(y/m));
        }
        static double Limit(double x,double low,double high){return Min(high,Max(low,x));}
        static void Walk(Seat a,InputFrame input,double speed,double dt,
                         double top=170,double bottom=465,double left=140,double right=820,bool aim=true)
        {
            double x=input.X,y=input.Y,m=Hypot(x,y);
            if(aim&&m>0&&m<.2){a.LookX=x;a.LookY=y;a.Moving=false;return;}
            double scale=speed*dt/Max(1,m);
            a.X=Limit(a.X+x*scale,left,right);
            a.Y=Limit(a.Y+y*scale,top,bottom);
            a.Moving=m>=.03;
            if(a.Moving){a.LookX=x;a.LookY=y;}
        }
        static double SegmentDistance(Point p,Point a,Point b)
        {
            var d=b-a;double len=Point.Dot(d,d);
            double t=len>0?Limit(Point.Dot(p-a,d)/len,0,1):0;
            return (p-a-d*t).Length;
        }
        void Shuffle<T>(IList<T> list)
        {
            for(int i=list.Count-1;i>0;i--){
                int j=(int)Floor(random.Next()*(i+1));
                T swap=list[i];list[i]=list[j];list[j]=swap;
            }
        }
        void SetupOriginal(string id)
        {
            switch(id)
            {
                case "lanternLabyrinth":
                    First=new Seat(330,430);Second=new Seat(630,430);
                    Lantern=new LanternState();layoutNative=LayoutCores;stepNative=StepLantern;
                    break;
                case "steamSluice":
                    First=new Seat(330,225);Second=new Seat(560,420);
                    Sluice=new SluiceState();Shuffle(Sluice.Slots);layoutNative=LayoutBolts;stepNative=StepSluice;
                    break;
                case "shieldVolley":
                    First=new Seat(440,400);Second=new Seat(530,425);
                    Volley=new ShieldState{Start=random.Next()<.5?1:-1};
                    layoutNative=LayoutTurrets;stepNative=StepVolley;
                    break;
                case "sledGale":
                    First=new Seat(0,0);Second=new Seat(0,0);
                    Sled=new SledState{Flip=random.Next()<.5};
                    layoutNative=LayoutSled;stepNative=StepSled;
                    break;
                case "barrelBlast":
                    First=new Seat(480,420);Second=new Seat(590,430);
                    Barrel=new BarrelState();Shuffle(Barrel.Order);layoutNative=LayoutBarrel;stepNative=StepBarrel;
                    break;
                case "ghostTether":
                    First=new Seat(250,435);Second=new Seat(710,435);
                    Rope=new TetherState();layoutNative=LayoutTether;stepNative=StepTether;
                    break;
                default: throw new NotSupportedException("No native simulation for "+id);
            }
        }
    }
}
