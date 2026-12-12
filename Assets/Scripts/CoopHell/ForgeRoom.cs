using System;
using System.Collections.Generic;

namespace CoopHell
{
    // Coordinates match the anvil floor in demo-b.js, in world units.
    public sealed class ForgeRoom : ClassicRoom
    {
        const double HandleReach=.62,Radius=1.46,BrakeRate=4.2,Edge=2.96;
        static readonly FloorPoint[] Spots={
            new FloorPoint(2.42,-1.62),new FloorPoint(2.57,-1.57),
            new FloorPoint(2.43,1.57),new FloorPoint(2.55,1.53)};
        static readonly FloorPoint[] Sites={
            new FloorPoint(.68,-2.56),new FloorPoint(.70,2.55),
            new FloorPoint(3.91,-.02),new FloorPoint(4.15,.18)};
        readonly int[] handle={-1,-1},opening={-1,-1},station={-1,-1},used={0,0},side=new int[2];
        readonly double[] next=new double[2],hit=new double[2],dash={-1,-1};
        readonly bool[] held=new bool[2],inside=new bool[2];
        readonly int[] grip=new int[2];
        readonly double power,tolerance;
        public readonly double[] Progress=new double[2];
        public readonly bool[] Shifted=new bool[2];
        public readonly List<FloorPoint> Cinders=new List<FloorPoint>(3);
        readonly List<double> cinderTimes=new List<double>(3);
        public bool Turning {get;private set;}
        public bool Recovering {get;private set;}
        public double Angle {get;private set;}
        public double Spin {get;private set;}
        public double Goal {get;private set;}
        public double Overheat {get;private set;}
        public double Pulse {get;private set;}
        public double StopGap {get{return Wrap(Goal-Angle)-Spin*Math.Abs(Spin)/(2*BrakeRate);}}
        public int Direction {get{return Math.Sign(StopGap);}}
        public bool Brake {get{return Math.Abs(StopGap)<=tolerance;}}
        public bool BeatReady {get{return Elapsed/.92%1<.38;}}
        double heatClock,snareUntil;
        int snareSeat=-1;
        static double Wrap(double a){return Math.Atan2(Math.Sin(a),Math.Cos(a));}
        static FloorPoint Position(int i,FloorPoint p){return new FloorPoint(i==0?-p.X:p.X,p.Y);}
        public FloorPoint Handle(int i){return Position(i,Sites[handle[i]]);}
        public FloorPoint Station(int i){return Position(i,Spots[station[i]]);}
        public FloorPoint Target(int i){return Turning?Handle(i):Station(i);}
        public double Reach(int i)
        {
            if(Turning)return HandleReach;
            string id=Id[i];
            double extra=id=="rope"?.68:id=="pickaxe"?.10:id=="barrel"?.29:id=="wand"?.21:0;
            return (.57+extra)*(Wears(i,"bucket")||Wears(i,"bellows")?.9:1);
        }
        public bool Near(int i){return Players[i].Distance(Target(i))<=Reach(i);}
        public ForgeRoom(Rules rules,uint seed,Body body=null,string left=null,string right=null,
                         bool boss=false,int needed=0,double duration=60,RoomRandom shared=null)
            : base(rules,shared??new RoomRandom(seed),body,left,right,boss,needed,duration)
        {
            power=boss?1.32:1.12;tolerance=boss?.27:.25;
            Stock();Players[0]=Handle(0);Players[1]=Handle(1);
        }
        int Draw(int excluded)
        {
            int count=0;
            for(int j=0;j<4;j++)if((excluded&(1<<j))==0)count++;
            int k=random.Index(count);
            for(int j=0;j<4;j++)if((excluded&(1<<j))==0&&k--==0)return j;
            throw new InvalidOperationException();
        }
        protected override void OnChange(int i)
        {
            held[i]=inside[i]=false;hit[i]=double.NegativeInfinity;next[i]=0;
        }
        void Stock()
        {
            for(int i=0;i<2;i++)
            {
                if(used[i]==15)used[i]=0;
                handle[i]=Draw(used[i]|(handle[i]<0?0:1<<handle[i]));
                used[i]|=1<<handle[i];
            }
            for(int i=0;i<2;i++)
            {
                int exclusions=station[i]<0?0:(1<<station[i])|(1<<opening[i]);
                opening[i]=station[i]=Draw(exclusions);
                Progress[i]=0;Shifted[i]=false;grip[i]=0;dash[i]=-1;OnChange(i);
            }
            Goal=Wrap(Angle+(random.Next()<.5?-1:1)*((Boss?1.32:2.30)+random.Next()*.4));
            Turning=true;Recovering=false;Spin=0;Overheat=heatClock=snareUntil=0;snareSeat=-1;
            Cinders.Clear();cinderTimes.Clear();
        }
        void Crank(double dt)
        {
            int drive=grip[0]==grip[1]?grip[0]:0;
            double before=Wrap(Goal-Angle);
            bool returning=Recovering&&drive*before>0;
            double wanted=drive*(returning?.64:Boss?1:.88);
            double rate=drive!=0&&drive*Spin>=0?3.1:BrakeRate;
            double v=Spin+Bound(wanted-Spin,-rate*dt,rate*dt),step=(Spin+v)*dt*.5;
            bool crossed=step*before>0&&Math.Abs(step)>=Math.Abs(before);
            bool caught=returning&&crossed||Recovering&&before==0&&Spin==0;
            Angle=caught?Goal:Wrap(Angle+step);Spin=caught?0:v;Recovering|=crossed;
            if(Spin!=0||Math.Abs(Wrap(Goal-Angle))>tolerance||!Near(0)||!Near(1))return;
            for(int i=0;i<2;i++)if(Keys[i].X!=0||Keys[i].Y!=0)return;
            Turning=false;Emit("forgeClang");
        }
        void Walk(int i,double dt)
        {
            var p=Players[i];bool rolling=dash[i]>=0,cranking=grip[i]!=0;
            var delta=Station(i)-p;
            double distance=delta.Length;
            var input=rolling?delta*(1/(distance==0?1:distance)):Stick(i,dt);
            double cinder=1;
            if(i==0)foreach(var hot in Cinders)if(p.Distance(hot)<=.55)cinder=.72;
            double scale=rolling||cranking||Wears(i,"barrel")?1:Approach(i,input,Target(i),Reach(i));
            if(cranking)input=default;
            Moving[i]=input.X!=0||input.Y!=0;
            double step=dt*4.85*Body.Speed(i,Forms[i])*(rolling?2.2:cinder)*scale;
            var target=(p+input*(step/Math.Max(1,input.Length))).Bounded(-4.55,4.55,-Edge,Edge);
            if(rolling&&distance==0)dash[i]=-1;
            var d=target-p;
            double inward=p.X*d.X+p.Y*d.Y,square=d.X*d.X+d.Y*d.Y,cross=p.X*d.Y-p.Y*d.X;
            double disc=Radius*Radius*square-cross*cross;
            if(inward<0&&disc>0)
            {
                double entry=Math.Max(0,(-inward-Math.Sqrt(disc))/square);
                if(entry<1)
                {
                    if(side[i]==0)side[i]=cross<0?-1:1;
                    double a=Math.Atan2(p.Y+d.Y*entry,p.X+d.X*entry);
                    Players[i]=FloorPoint.Polar(a+side[i]*(1-entry)*d.Length/Radius,Radius);
                    return;
                }
            }
            Players[i]=target;
            if(target.Length>=Radius+.14)side[i]=0;
        }
        bool Assist(int i){return Shifted[i]&&Progress[i]<.88&&Near(i);}
        void Give(int i,double amount)
        {
            if(Progress[i]<1)Progress[i]=Math.Min(1,Progress[i]+amount);
            else if(Assist(1-i))Progress[1-i]=Math.Min(.88,Progress[1-i]+amount*.53);
        }
        void RemoveCinder(int index){Cinders.RemoveAt(index);cinderTimes.RemoveAt(index);}
        void Hazards(double dt)
        {
            for(int j=Cinders.Count-1;j>=0;j--)if(Elapsed-cinderTimes[j]>=6)RemoveCinder(j);
            for(int i=0;i<2;i++)if(dash[i]>=0)
            {
                dash[i]+=dt;
                if(!Turning&&Near(i))
                {
                    dash[i]=-1;Give(i,power*.32);Emit("rockBreak");
                    if(Cinders.Count<3)
                    {
                        var p=Station(i)+FloorPoint.Polar(random.Next()*Math.PI*2,.9+random.Next()*.6);
                        Cinders.Add(p.Bounded(-4.2,4.2,-Edge+.3,Edge-.3));cinderTimes.Add(Elapsed);
                    }
                }
                else if(dash[i]>1.1||Turning)dash[i]=-1;
            }
            if(!Turning&&(Wears(1,"bucket")||Wears(0,"bucket")))
            {
                if(Overheat>0)Overheat=Math.Max(0,Overheat-dt);
                else if((heatClock+=dt)>=5){heatClock=0;Overheat=4;}
            }
        }
        bool Work(int i,double dt,bool focus)
        {
            bool at=Near(i),fresh=!held[i]||at!=inside[i];
            inside[i]=at;held[i]=Keys[i].Held;
            string id=Id[i];Gesture use=FormTools.Use(id);
            bool tap=Motors[i].Action||use==Gesture.Tap&&held[i]&&fresh;
            if(i==1&&Keys[i].Pressed)for(int j=0;j<Cinders.Count;j++)
                if(Cinders[j].Distance(Players[i])<=1.45){RemoveCinder(j);Emit("quenchSteam");break;}
            if(!at)
            {
                hit[i]=double.NegativeInfinity;
                if(Wears(i,"barrel")&&Keys[i].Pressed&&dash[i]<0&&Progress[i]<1)
                {dash[i]=0;Emit("formBarrel");return false;}
                if(Keys[i].Pressed&&Elapsed>=next[i]&&!Moving[i]){next[i]=Elapsed+.18;Emit("forgeMiss");}
                return false;
            }
            if(Progress[i]==1&&!Assist(1-i)||!tap)return false;
            double twin=snareSeat!=i&&snareUntil>Elapsed?2:1;
            if(use==Gesture.Hold)
            {
                if(fresh){Emit(FormTools.Sound(id));if(id=="lantern")Emit("lanternBeam");}
                Give(i,power*dt*.23*Body.Action(i)*(Wears(i,"lantern")?.85:1)*twin);return true;
            }
            if(Elapsed<next[i])return false;
            bool beat=id=="hammer"||id=="key",mash=!beat&&id!="barrel"&&id!="bucket"&&use==Gesture.Tap;
            double recoil=Wears(i,"rope")?.70:Wears(i,"bucket")?.62:0;
            next[i]=Elapsed+Math.Max(mash?.29:.40,recoil)*(1/Body.Action(i));
            bool strong=beat&&BeatReady;
            Give(i,power*(strong?.30:mash?.115:.225)*(focus&&i==0?1.5:1)*twin);
            Emit(FormTools.Sound(id));Emit(strong?"rhythmHit":id=="pickaxe"?"rockBreak":"forgeClang");
            if(Wears(i,"rope")){snareSeat=i;snareUntil=Elapsed+2.2;Emit("formRope");}
            if(Wears(i,"bucket")&&Overheat>0){Overheat=0;Give(0,power*.12);Give(1,power*.12);Emit("quenchSteam");}
            return true;
        }
        protected override void Advance(double dt)
        {
            Pulse=Math.Max(0,Pulse-2.8*dt);
            for(int i=0;i<2;i++)grip[i]=Turning&&Near(i)&&Keys[i].Y==0?Math.Sign(Keys[i].X):0;
            Walk(0,dt);Walk(1,dt);
            if(Flash>0){Flash=Math.Max(0,Flash-dt);if(Flash==0)Stock();return;}
            Hazards(dt);
            if(Turning){Crank(dt);return;}
            bool focus=Id[1]=="lantern"&&Keys[1].Held&&Near(1),any=false;
            for(int i=0;i<2;i++)if(Work(i,dt,focus)){hit[i]=Elapsed;any=true;}
            if(any&&Elapsed-hit[0]<=.22&&Elapsed-hit[1]<=.22)
            {
                bool both=FormTools.Use(Id[0])==Gesture.Hold&&FormTools.Use(Id[1])==Gesture.Hold;
                double amount=power*(both?dt*.095:.032);
                for(int i=0;i<2;i++){Give(i,amount);if(FormTools.Use(Id[i])!=Gesture.Hold)hit[i]=double.NegativeInfinity;}
                if(Pulse==0)Emit("coopCombo");
                Pulse=1;
            }
            for(int i=0;i<2;i++)if(!Shifted[i]&&Progress[i]>=.5)
            {
                station[i]=Draw(station[i]<2?3:12);
                Shifted[i]=true;inside[i]=false;hit[i]=double.NegativeInfinity;
            }
            if(Progress[0]==1&&Progress[1]==1){Complete++;Flash=.46;}
        }
    }
}
