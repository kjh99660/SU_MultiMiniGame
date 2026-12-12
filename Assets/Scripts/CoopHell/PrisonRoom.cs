using System;
using System.Collections.Generic;

namespace CoopHell
{
    public sealed class PrisonRoom : ClassicRoom
    {
        public enum Objective { Runes, Bridge, Warden, Open }
        public enum WardenStep { Waiting, Reveal, Catch, Watch, Shuffle, Guess, Done }
        public enum TargetType { None, Rune, Start, Ghost, Snare }
        public struct Target
        {
            public TargetType Kind;
            public FloorPoint Point;
            public int Index;
            internal double gap;
            internal void Offer(TargetType kind,FloorPoint actor,FloorPoint p,int id,double radius)
            {
                double d=actor.Distance(p,Depth);
                if(d>radius||Kind!=TargetType.None&&gap<=d)return;
                Kind=kind;Point=p;Index=id;gap=d;
            }
        }
        public sealed class Trail
        {
            public FloorPoint[] Points;
            public int Next;
            public bool Active,Done;
            public double FellAt;
        }
        public sealed class Ghost
        {
            public int Id,Slot;
            public FloorPoint Position;
            public bool Lit;
            public double SnaredUntil;
            internal int from=-1;
            internal double start,end;
        }
        struct Beat {public double start,end;public int a,b,c,d;}
        const double Depth=1.75;
        static readonly int[] tallRows={232,269,306,343,380},shortRows={254,311,368};
        static readonly int[] tallColumns={269,322,374,427,480,533,586,638,691},shortColumns={303,421,539,657};
        static readonly double[] longTempo={.62,.32,.30,.28,.34,.52,.32,.28,.30,.34},shortTempo={.56,.30,.28,.50,.30,.32};
        static readonly int[] fullBridge={225,397,298,397,298,351,370,351,370,282,448,282,448,222};
        static readonly int[] shortBridge={283,369,370,369,370,282,448,282,448,222};
        readonly RoomRandom wander;
        readonly Beat[] beats;
        readonly FloorPoint[] slots;
        readonly double[] tempo;
        readonly double[] recoil=new double[2];
        readonly bool[] used=new bool[2];
        readonly int[] choices=new int[7];
        double heatClock,sway,hotUntil,opened;
        int beatIndex;
        FloorPoint lightFrom,lightTo;
        bool lantern;
        public readonly int[] Rows,Columns,Rungs,Links;
        public readonly bool[][] Matched;
        public readonly int[] Armed={-1,-1};
        public readonly int Goal,Steps,Keeper;
        public readonly Trail[] Trails={new Trail(),new Trail()};
        public readonly Ghost[] Ghosts;
        public int KeysFound {get;private set;}
        public int Hot {get;private set;}=-1;
        public int Pairs {get;private set;}
        public double RetryAt {get;private set;}
        public double WardenAge {get;private set;}
        public int Guesses {get;private set;}
        public WardenStep Phase {get;private set;}
        public Objective Task {get{return KeysFound>=Steps?Objective.Open:(Objective)KeysFound;}}
        public PrisonRoom(Rules rules,uint seed,Body body=null,string left=null,string right=null,
                          bool boss=false,int needed=0,double duration=60,RoomRandom shared=null)
            :base(rules,shared??new RoomRandom(seed),body,left,right,boss,needed,duration)
        {
            Steps=boss?3:Math.Min(3,Needed);
            wander=new RoomRandom((uint)(random.Next()*4294967296.0));
            var draws=new double[4];
            for(int i=0;i<4;i++)draws[i]=random.Next();
            var ladder=new RoomRandom((uint)(draws[3]*4294967296.0));
            Rows=(int[])(boss?shortRows:tallRows).Clone();Columns=(int[])(boss?shortColumns:tallColumns).Clone();
            Rungs=new int[Columns.Length];Links=new int[Rows.Length];Goal=boss?2:Rows.Length;
            Matched=new[]{new bool[Rows.Length],new bool[Rows.Length]};
            for(int i=0;i<Rungs.Length;i++)Rungs[i]=(int)((i<4?draws[i]:ladder.Next())*(Rows.Length-1));
            for(int i=0;i<Rows.Length;i++)
            {
                int row=i;
                foreach(int r in Rungs)if(row==r||row==r+1)row=2*r+1-row;
                Links[i]=row;
            }
            var route=boss?shortBridge:fullBridge;
            for(int i=0;i<2;i++)
            {
                var points=Trails[i].Points=new FloorPoint[route.Length/2];
                for(int j=0;j<points.Length;j++)points[j]=new FloorPoint(i==0?route[j*2]:960-route[j*2],route[j*2+1]);
            }
            int n=boss?5:7;Keeper=random.Index(n);tempo=boss?shortTempo:longTempo;beats=new Beat[tempo.Length];
            slots=new FloorPoint[n];Ghosts=new Ghost[n];
            for(int j=0;j<n;j++)
            {
                slots[j]=new FloorPoint(190+j*580.0/(n-1),j%2==1?302:248);
                Ghosts[j]=new Ghost{Id=j,Slot=j,Position=slots[j]};
            }
            Players[0]=new FloorPoint(250,374);Players[1]=new FloorPoint(710,374);
        }
        protected override void OnChange(int i){used[i]=false;}
        public FloorPoint Rune(int i,int id){return new FloorPoint(i==0?181:779,Rows[id]);}
        public int OtherEnd(int seat,int index){return seat==0?Links[index]:Array.IndexOf(Links,index);}
        double Reach(int i)
        {
            string f=Id[i];
            double extra=f=="rope"?15:(f=="pickaxe"||f=="crystal"||f=="wand"||f=="lantern")?8:0;
            return (52+extra)*(Wears(i,"lantern")||Wears(i,"bellows")?.85:1);
        }
        static double LineGap(FloorPoint p,FloorPoint a,FloorPoint b,double extent=1)
        {
            var d=b-a;var v=p-a;d.Y*=Depth;v.Y*=Depth;
            double t=Bound((v.X*d.X+v.Y*d.Y)/Math.Max(1,d.X*d.X+d.Y*d.Y),0,extent);
            return (v-d*t).Length;
        }
        public bool IsLit(FloorPoint p){return lantern&&LineGap(p,lightFrom,lightTo,1.15)<=95;}
        public Target Select(int i)
        {
            var a=Players[i];Target selected=default;
            if(Task==Objective.Runes&&Elapsed>=RetryAt)
                for(int id=0;id<Rows.Length;id++)
                {
                    if(Matched[i][id]||Armed[i]==id)continue;
                    var p=Rune(i,id);
                    selected.Offer(TargetType.Rune,a,p,id,(i==1&&Hot==id||i==0&&IsLit(p))?42:32);
                }
            if(Task==Objective.Bridge&&!Trails[i].Active&&!Trails[i].Done)
                selected.Offer(TargetType.Start,a,Trails[i].Points[0],i,30);
            if(Task==Objective.Warden)
            {
                if(i==1&&(Phase==WardenStep.Reveal||Phase==WardenStep.Guess))
                    foreach(var g in Ghosts)selected.Offer(TargetType.Ghost,a,g.Position,g.Id,Reach(i));
                if(i==0&&Phase==WardenStep.Catch)selected.Offer(TargetType.Ghost,a,Ghosts[Keeper].Position,Keeper,Reach(i));
                if(i==0&&Wears(0,"rope")&&(Phase==WardenStep.Watch||Phase==WardenStep.Shuffle||Phase==WardenStep.Guess))
                    foreach(var g in Ghosts)if(g.SnaredUntil<=Elapsed)
                        selected.Offer(TargetType.Snare,a,g.Position,g.Id,Reach(i)+20);
            }
            return selected;
        }
        void SetPhase(WardenStep phase){Phase=phase;WardenAge=0;}
        void Award()
        {
            KeysFound++;Complete=KeysFound*Needed/Steps;Emit("coopCombo");
            if(Task==Objective.Warden)SetPhase(WardenStep.Reveal);
            if(Task==Objective.Open){opened=Elapsed;Moving[0]=Moving[1]=false;}
        }
        void Link(int a,int b)
        {
            Matched[0][a]=Matched[1][b]=true;Pairs++;Emit("pinLock");if(Pairs==Goal)Award();
        }
        void Use(int i,Target t)
        {
            Emit(FormTools.Sound(Id[i]));
            if(Wears(i,"rope")||Wears(i,"bucket"))recoil[i]=Elapsed+(Wears(i,"rope")?.8:.6);
            if(t.Kind==TargetType.Snare){Ghosts[t.Index].SnaredUntil=Elapsed+2.4;Emit("formRope");return;}
            if(t.Kind==TargetType.Start)
            {
                var trail=Trails[i];trail.Active=true;trail.Next=1;trail.FellAt=0;Emit("boltWarn");return;
            }
            if(t.Kind==TargetType.Ghost)
            {
                Emit("ghostTag");
                if(Phase==WardenStep.Reveal){Ghosts[Keeper].Lit=true;SetPhase(WardenStep.Catch);}
                else if(Phase==WardenStep.Guess&&t.Index==Keeper){SetPhase(WardenStep.Done);Award();}
                else {Guesses++;Ghosts[Keeper].Lit=true;SetPhase(WardenStep.Watch);}
                return;
            }
            if(i==1&&Hot==t.Index)
            {
                int j=Array.IndexOf(Links,t.Index);Hot=-1;Emit("quenchSteam");
                if(!Matched[0][j]){Armed[0]=Armed[1]=-1;Link(j,t.Index);return;}
            }
            Armed[i]=t.Index;Emit("soulLatch");
            int a=Armed[0],b=Armed[1];
            if(a<0||b<0)return;
            Armed[0]=Armed[1]=-1;
            if(Links[a]!=b){ RetryAt=Elapsed+(Boss?.75:1.35)*(1/Body.Action(0)+1/Body.Action(1))/2;return; }
            Link(a,b);
        }
        void Heat(double dt)
        {
            if(Hot>=0&&(hotUntil<=Elapsed||Task!=Objective.Runes))Hot=-1;
            if(!Wears(1,"bucket")||Task!=Objective.Runes||Hot>=0)return;
            if((heatClock+=dt)<4)return;
            heatClock=0;int n=0;
            for(int j=0;j<Rows.Length;j++)if(!Matched[1][j])choices[n++]=j;
            if(n>0){Hot=choices[wander.Index(n)];hotUntil=Elapsed+5;}
        }
        void MakeBeats()
        {
            int start=Ghosts[Keeper].Slot,k=start;double at=0;
            for(int i=0;i<tempo.Length;i++)
            {
                bool slow=tempo[i]>.45,last=i==tempo.Length-1;
                int a=i%2==0||last?k:wander.Index(Ghosts.Length),n=0;
                for(int j=0;j<Ghosts.Length;j++)
                    if(j!=a&&Math.Abs(j-a)<=(last||slow?2:1)&&(!last||j!=start))choices[n++]=j;
                int b=choices[wander.Index(n)],c=-1,d=-1;
                if(!slow&&wander.Next()<.65)
                {
                    n=0;
                    for(int j=0;j<Ghosts.Length-1;j++)if(j+1<Math.Min(a,b)||j>Math.Max(a,b))choices[n++]=j;
                    if(n>0){c=choices[wander.Index(n)];d=c+1;}
                }
                if(k==a||k==b)k=a+b-k;
                if(c>=0&&(k==c||k==d))k=c+d-k;
                beats[i]=new Beat{a=a,b=b,c=c,d=d,start=at,end=at+tempo[i]};
                at+=tempo[i];
            }
        }
        void Swap(int a,int b,Beat beat)
        {
            Ghost left=null,right=null;
            foreach(var g in Ghosts)if(g.Slot==a)left=g;else if(g.Slot==b)right=g;
            if(left.SnaredUntil>Elapsed||right.SnaredUntil>Elapsed)return;
            left.start=right.start=beat.start;left.end=right.end=beat.end;
            left.from=a;right.from=b;left.Slot=b;right.Slot=a;
        }
        void MoveGhosts(double dt)
        {
            WardenAge+=dt;
            sway=Bound(sway+(Phase==WardenStep.Reveal||Phase==WardenStep.Catch?dt:-dt)*2);
            if(Phase==WardenStep.Shuffle)
                while(beatIndex<beats.Length&&WardenAge>=beats[beatIndex].start)
                {
                    var beat=beats[beatIndex++];Swap(beat.a,beat.b,beat);
                    if(beat.c>=0)Swap(beat.c,beat.d,beat);
                }
            foreach(var g in Ghosts)
            {
                var p=slots[g.Slot];
                if(g.from<0)
                {
                    g.Position=new FloorPoint(p.X+Math.Cos(Elapsed*1.7+g.Id*1.3)*16*sway,
                        p.Y+Math.Sin(Elapsed*1.3+g.Id*2.1)*9*sway);
                    continue;
                }
                var a=slots[g.from];var d=p-a;d.Y*=Depth;
                double f=Bound((WardenAge-g.start)/(g.end-g.start));f=f*f*(3-2*f);
                double length=Math.Max(1,d.Length),bow=Bound(length*.32,22,46)*Math.Sin(Math.PI*f);
                g.Position=new FloorPoint(a.X+d.X*f-d.Y/length*bow,a.Y+(d.Y*f+d.X/length*bow)/Depth);
                if(WardenAge>=g.end)g.from=-1;
            }
            if(Phase==WardenStep.Watch&&WardenAge>=(Boss?.65:.95))
            {
                Ghosts[Keeper].Lit=false;SetPhase(WardenStep.Shuffle);sway=0;MakeBeats();beatIndex=0;
            }
            else if(Phase==WardenStep.Shuffle&&WardenAge>=beats[beats.Length-1].end)SetPhase(WardenStep.Guess);
        }
        double Footwork(int i,Target t,FloorPoint stick)
        {
            if(Wears(i,"barrel"))return 1;
            var a=Players[i];var target=t.Point;bool has=t.Kind!=TargetType.None;
            double radius=t.Kind==TargetType.Ghost?Reach(i):32;
            if(Task==Objective.Bridge)
            {
                var trail=Trails[i];if(trail.Done)return 1;
                int k=trail.Next;target=trail.Points[k];has=true;
                if(k>0&&a.Distance(trail.Points[k-1],Depth)<a.Distance(target,Depth))target=trail.Points[k-1];
                radius=trail.Active?26:30;
            }
            else if(Task==Objective.Runes&&Armed[i]<0)
            {
                int peer=Armed[1-i];
                if(peer>=0){target=Rune(i,OtherEnd(1-i,peer));has=true;}
                else if(!has)
                {
                    double best=double.PositiveInfinity;
                    for(int j=0;j<Rows.Length;j++)if(!Matched[i][j])
                    {
                        var p=Rune(i,j);double gap=a.Distance(p,Depth);
                        if(gap<best){best=gap;target=p;has=true;}
                    }
                }
            }
            return has?Approach(i,stick,target,radius,Depth):1;
        }
        void Follow(int i)
        {
            var path=Trails[i];if(!path.Active)return;
            var points=path.Points;var a=Players[i];int next=path.Next;
            for(int j=next;j<points.Length;j++)if(a.Distance(points[j],Depth)<=26)path.Next=j+1;
            if(path.Next>next)Emit("soulLatch");
            if(path.Next==points.Length){path.Active=false;path.Done=true;Emit("pinLock");return;}
            for(int j=1;j<points.Length;j++)if(LineGap(a,points[j-1],points[j])<=26)return;
            foreach(var p in points)if(a.Distance(p,Depth)<=38)return;
            path.Active=false;path.Next=0;path.FellAt=Elapsed;
            Players[i]=points[0]+new FloorPoint(i==0?-14:14,0);
            Moving[i]=false;Drift[i]=default;Emit("cartHit");
        }
        readonly Target[] offers=new Target[2];
        public override Outcome Tick(double dt,InputFrame first,InputFrame second)
        {
            if(Result!=Outcome.Playing||dt<=0)return Result;
            Keys[0]=first;Keys[1]=second;
            for(int i=0;i<2;i++)Motors[i].Update(dt,Keys[i],FormTools.Use(Id[i]));
            if(Task==Objective.Open)
            {
                Elapsed+=dt;if(Boss||Elapsed-opened>=1.10)Result=Outcome.Won;
                return Result;
            }
            if(!Boss)
            {
                dt=Math.Min(dt,TimeLeft);Freeze.Grant(Body);
                double held=Freeze.Step(dt,TimeLeft,first.Freeze,second.Freeze);if(Freeze.Started)Emit("spell");
                TimeLeft=Math.Max(0,TimeLeft-(dt-held));
            }
            Advance(dt);
            if(Task==Objective.Open&&Boss)Result=Outcome.Won;
            else if(Task!=Objective.Open&&!Boss&&TimeLeft==0)Result=Outcome.Lost;
            return Result;
        }
        protected override void Advance(double dt)
        {
            lantern=Wears(1,"lantern");lightFrom=Players[1];lightTo=Players[0];
            Heat(dt);
            for(int i=0;i<2;i++){if(!Keys[i].Held)used[i]=false;offers[i]=Select(i);}
            Elapsed+=dt;
            for(int i=0;i<2;i++)if(offers[i].Kind!=TargetType.None&&Motors[i].Action&&!used[i]&&Elapsed>=recoil[i])
            {
                if(FormTools.Use(Id[i])==Gesture.Hold)used[i]=true;
                Use(i,offers[i]);
            }
            if(Task==Objective.Open){Moving[0]=Moving[1]=false;return;}
            for(int i=0;i<2;i++)
            {
                var v=Stick(i,dt);Moving[i]=v.X!=0||v.Y!=0;
                double norm=Math.Max(1,v.Length);
                double step=dt*(Boss?263:224)*Body.Speed(i,Forms[i])*Footwork(i,offers[i],v);
                var raw=new FloorPoint(v.X/norm,v.Y/(norm*Depth));
                Players[i]=(Players[i]+raw*(step/Math.Max(1,raw.Length))).Bounded(153,807,218,405);
            }
            if(Task==Objective.Bridge){Follow(0);Follow(1);if(Trails[0].Done&&Trails[1].Done)Award();}
            else if(Task==Objective.Warden)MoveGhosts(dt);
        }
    }
}
