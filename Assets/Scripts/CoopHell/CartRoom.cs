using System;

namespace CoopHell
{
    public sealed partial class CartRoom
    {
        void Gain(double amount=1.35,double max=2)
        {
            if(Health>0&&Phase!=RailPhase.Braking)Boost=Math.Max(Boost,Math.Min(max,Boost+amount));
        }
        void Dodge(RailHazard h){if(!Trial&&h.Dodge)Emit("dodge",0);Gain();}
        bool CanGuard(){return (Forms[0]=="shield"||Forms[1]=="shield")&&GuardCooldown==0&&(!Wears(0,"shield")||inputs[0].Held);}
        void Damage()
        {
            if(Health==0)return;
            if(GuardReady){GuardReady=false;GuardCooldown=7;Emit("shieldBlock",Forms[0]=="shield"?0:1);return;}
            Health--;ram=0;Speed=Math.Max(0,Speed-1.65);Speed=Math.Max(0,Speed-Boost);Boost=0;Emit("hit");
        }
        void UpdateHazards()
        {
            foreach(var h in Hazards)
            {
                h.Ahead=h.At-Distance;
                h.Warning=h.State!=RailState.Hidden&&!h.Resolved&&h.Ahead<=(Trial?31:39)&&h.Ahead>=-.65;
                bool rock=h.Type==Obstacle.Rock&&Smashes(Forms[0])&&!h.Resolved;
                h.Armed=(h.Attackable||rock)&&h.Ahead>=-.12&&!h.Pending&&h.Ahead<=(rock?MeleeRange+Speed*.18:SpellRange);
            }
        }
        void Board(double dt)
        {
            for(int i=0;i<2;i++)
            {
                var a=Actors[i];var p=inputs[i];if(a.Boarded)continue;
                double side=i==0?-1:1,x=side*.55,z=.13;
                if(a.Board==0)
                {
                    double dx=p.X,dz=p.Y;
                    if(dx==0&&dz==0&&p.Held){dx=x-a.X;dz=z-a.Z;}
                    double step=4.8*dt/Math.Max(1,Math.Sqrt(dx*dx+dz*dz));
                    double nextX=Clamp(a.X+dx*step,-3.6,3.6),nextZ=Clamp(a.Z+dz*step,-2.9,2.6);
                    bool captured=side*dx<0&&Math.Abs(nextZ-z)<=1.30&&side*a.X>=side*x&&side*nextX<=1.22;
                    a.X=captured?side*1.22:nextX;a.Z=nextZ;
                    if(!captured&&new FloorPoint(a.X-x,a.Z-z).Length>.76)continue;
                    a.EntryX=a.X;a.EntryZ=a.Z;
                }
                a.Board=Math.Min(1,a.Board+dt/.18);
                double t=Ease(a.Board);
                a.X=a.EntryX+(x-a.EntryX)*t;a.Z=a.EntryZ+(z-a.EntryZ)*t;
                if(a.Boarded){a.X=x;a.Z=z;Emit("board",i);}
            }
            if(Actors[0].Boarded&&Actors[1].Boarded)Change(RailPhase.Rails);
        }
        public RailHazard FindPit()
        {
            foreach(var h in Hazards)if(h.Type==Obstacle.Pit&&h.Warning&&h.Ahead>=GapRadius&&
                (h.Covers(TargetLane)||h.Occupies(Lane)))return h;
            return null;
        }
        public bool JumpWindow(bool lead=false)
        {
            var pit=FindPit();if(pit==null)return false;
            double eta=(pit.Ahead-GapRadius)/Math.Max(Speed,3.15);
            double window=(pit.Lanes==7||Forms[0]=="rope"?1.15:.86)*DodgeScale;
            return lead?eta<=window+.36:Pit==null&&eta<=window;
        }
        public bool Reserved {get{return Pit!=null||JumpWindow(true);}}
        void JumpInput()
        {
            bool reserved=Reserved,both=true;
            for(int i=0;i<2;i++)
            {
                var p=inputs[i];bool tap=!p.Held&&p.Pressed;
                if(p.Held&&!jumpHeld[i]||tap){until[i]=Elapsed+.36*DodgeScale;spent[i]=false;blocked[i]=false;}
                if(reserved&&(p.Held||tap))blocked[i]=true;
                jumpHeld[i]=p.Held;
                both&=!spent[i]&&(p.Held||until[i]>=Elapsed);
            }
            if(!both||!JumpWindow())return;
            var swing=Combat[0];if(swing?.Phase=="windup"&&swing.Target!=null)swing.Target.Pending=false;
            Pit=FindPit();
            Combat[0]=new Motion{Duration=.36,Phase="jump",Target=Pit,Form=Forms[0],FromAt=Distance};
            Emit("jump",0);if(Forms[0]=="rope")Emit("grapple",0);
            spent[0]=spent[1]=true;
        }
        void StepJump(double dt)
        {
            if(Pit==null)return;
            jumpAge+=dt;
            double across=Clamp((Distance-Pit.At+GapRadius)/(2*GapRadius));
            double landing=Clamp((Distance-Pit.At-GapRadius)/.55);
            bool grapple=Combat[0]?.Form=="rope"&&Combat[0].Phase=="jump";
            double rise=Distance<Pit.At-GapRadius?Ease(Clamp(jumpAge/(grapple?.29:.15))):1;
            Jump=((grapple?.55:.70)+(grapple?.55:.30)*Math.Sin(across*Math.PI))*rise*(1-Ease(landing));
            if(landing==1){Pit=null;jumpAge=0;Emit("land",0);}
        }
        void Steer(double dt,int intent)
        {
            double agility=(Body.Speed(0,Forms[0])+Body.Speed(1,Forms[1]))*.5*(Wears(0,"barrel")?.82:1);
            if(intent==0)laneWait=0;
            else if(laneWait==0)
            {
                int next=(int)Clamp(TargetLane+intent,0,2);
                if(next!=TargetLane){TargetLane=next;hopTime=.30;Emit("switch",Trial?1:0);}
                laneWait=.48/agility;
            }
            Lane=Move(Lane,TargetLane,tune.Steering*agility*dt);
        }
        void AdvanceThreats(double dt)
        {
            foreach(var h in Hazards)
            {
                if(h.Resolved)continue;
                double f=h.ExposedUntil>Elapsed?.46:h.DouseUntil>Elapsed?.40:1;
                if(h.Type==Obstacle.Bolt&&h.Ahead<=31)
                {
                    if(!h.Launched){h.Launched=true;Emit("hostileShot",1);}
                    h.At-=BoltSpeed*dt*f;
                }
                if(!h.Creature)continue;
                if(h.SnaredUntil>Elapsed){h.At=Distance+Speed*dt+h.SnareAhead;continue;}
                if(h.Snared){Impact(h,0,"rope");continue;}
                if(h.State==RailState.Hidden)
                {
                    if(h.Ahead>(Trial?22:35))continue;
                    h.State=RailState.Ahead;
                    if(Wears(1,"bucket")&&h.Type==Obstacle.Ward)h.Overheated=heated++%2==0;
                    Emit("approach");
                }
                if(h.State==RailState.Ahead)
                {
                    double v=Chase*f;h.At-=v*dt;
                    if(h.Ahead<=22)h.Lane=Move(h.Lane,Lane,dt*v*.56);
                    if(h.At-Distance>3.3+(Speed+Chase)*(h.Dual?1.2:.95))continue;
                    h.State=RailState.Windup;h.StrikeLane=(int)Math.Floor(Lane+.5);Emit("windup");
                }
                if(h.State==RailState.Windup)
                {
                    h.Windup=Math.Min(1,h.Windup+dt/(h.Dual?2:1.35));
                    h.Lane=Move(h.Lane,h.StrikeLane,dt*3);
                    h.At=Math.Max(Distance+Speed*dt+1.65,h.At-Chase*dt);
                }
            }
        }
        void StrikeThreats()
        {
            foreach(var h in Hazards)
            {
                if(h.State!=RailState.Windup||h.Windup<1||h.SnaredUntil>Elapsed)continue;
                Emit("enemyStrike");
                if(h.At-Distance<=3.3&&Math.Abs(Lane-h.StrikeLane)<.54&&Pit==null)
                {h.State=RailState.Hit;Damage();}
                else{h.State=RailState.Passed;h.Dodge=true;Dodge(h);}
            }
        }
        void Travel(double dt,double oldLane)
        {
            double next=Distance+Speed*dt;
            foreach(var h in Hazards)
            {
                if(h.Resolved||h.Creature)continue;
                if(h.Type==Obstacle.Pit)
                {
                    double near=h.At-GapRadius,far=h.At+GapRadius;
                    if(next<near)continue;
                    if(Distance<near)h.Dodge=!h.Occupies(oldLane)&&Math.Abs(Lane-h.Lane)<1.2;
                    bool jumped=Pit==h;
                    if(Distance<far&&h.Occupies(Lane)&&!jumped){h.State=RailState.Hit;Damage();}
                    else if(next>=far){h.State=RailState.Passed;if(jumped)Gain();else Dodge(h);}
                    if(jumped&&h.Lanes==7)Jumped=true;
                }
                else if(next>=h.At-(h.Type==Obstacle.Rock?2.65:0))
                {
                    if(!h.Occupies(Lane))
                    {h.Dodge=Math.Abs(Lane-h.Lane)<1.2;h.State=RailState.Passed;Dodge(h);}
                    else{h.State=RailState.Broken;Damage();}
                }
            }
            Distance=next;
        }
        void ResetTrial(bool success)
        {
            if(success)Complete++;
            Flash=success?.55:0;
            if(Complete>=Needed){Result=Outcome.Won;return;}
            for(int i=0;i<2;i++){until[i]=double.NegativeInfinity;spent[i]=blocked[i]=true;Combat[i]=null;}
            StopLane=retry.Index(3);Brake=0;Distance=0;Speed=tune.Cruise;Health=MaxHealth;
            Jump=jumpAge=Boost=hopTime=ram=0;Pit=null;Jumped=false;
            GuardReady=CanGuard();GuardCooldown=0;
            Reset=success?.52:.76;Phase=RailPhase.Rails;PhaseTime=0;
            Course(retry);UpdateHazards();
        }
        static int Agree(double a,double b){int x=Math.Sign(a);return x==Math.Sign(b)?x:0;}
        void Drive(double dt)
        {
            JumpInput();
            int steer=Agree(inputs[0].X,inputs[1].X),gas=-Agree(inputs[0].Y,inputs[1].Y);
            bool braking=Phase==RailPhase.Braking,settling=braking&&Stopped;
            double bonus=braking?0:Math.Max(Boost,ram>0?1.25:0);
            double cruise=tune.Cruise*(1+(Trial?0:.14*Clamp((Distance-280)/340)));
            double target=settling||gas<0?3.15:(gas>0?tune.Max:cruise)+bonus;
            bool rolling=!Trial&&Phase==RailPhase.Rails&&PhaseTime<=.62;
            double motor=rolling?tune.Cruise*Ease(PhaseTime/.62):target;
            double rate=rolling?9.5:braking&&(settling||gas<0)?tune.Acceleration*1.6:
                gas!=0||bonus!=0&&Speed<target?tune.Acceleration:1.95;
            Speed=Move(Speed,Math.Min(target,motor),dt*rate);
            double oldLane=Lane;
            Steer(dt,settling?0:steer);AdvanceThreats(dt);UpdateHazards();
            StepAttacks(dt);if(!Reserved)Attack();
            Travel(dt,oldLane);StepJump(dt);StrikeThreats();
            if(Health==0)
            {
                if(Trial)ResetTrial(false);else Finish(Outcome.Lost,"crash");
                return;
            }
            if(Phase==RailPhase.Rails)foreach(var h in Hazards)
                if(h.Creature&&h.State!=RailState.Hidden&&!h.Resolved){Change(RailPhase.Ambush);break;}
            if(Distance>=Length-(Trial?14:18)&&Phase!=RailPhase.Braking)Change(RailPhase.Braking);
            if(Phase==RailPhase.Braking)
            {
                if(!Stopped)Brake=Math.Abs(Lane-StopLane)<.42&&gas<0&&Speed<=4.10?Math.Min(.65,Brake+dt):0;
                if(Distance>=Length)
                {
                    Distance=Length;
                    if(Trial)ResetTrial(Jumped);else Finish(Outcome.Won,"stopped");
                    return;
                }
            }
            UpdateHazards();
        }
        public Outcome Tick(double dt,InputFrame first,InputFrame second,double wall=-1)
        {
            if(Result!=Outcome.Playing||dt<=0)return Result;
            if(wall<0)wall=dt;
            inputs[0]=first;inputs[1]=second;
            for(int i=0;i<2;i++)Motors[i].Update(dt,inputs[i],FormTools.Use(Forms[i]));
            if(Phase==RailPhase.Resolving)inputs[0]=inputs[1]=default;
            Elapsed+=wall;PhaseTime+=wall;Flash=Math.Max(0,Flash-dt);
            Boost=Math.Max(0,Boost-dt*.28);ram=Math.Max(0,ram-dt);
            GuardCooldown=Math.Max(0,GuardCooldown-dt);GuardReady=CanGuard();
            double hop=hopTime;hopTime=Math.Max(0,hopTime-dt);if(hop>0&&hopTime==0)Emit("land",Trial?1:0);
            laneWait=Math.Max(0,laneWait-dt);
            for(int i=0;i<2;i++)cooldown[i]=Math.Max(0,cooldown[i]-dt);
            if(Phase==RailPhase.Resolving)
            {
                Speed=Move(Speed,0,wall*8);Jump=Move(Jump,0,wall*2.2);
                if(PhaseTime>=1.65){Change(Pending==Outcome.Won?RailPhase.Won:RailPhase.Lost);Result=Pending;}
                return Result;
            }
            if(Trial&&Reset>0){Reset=Math.Max(0,Reset-dt);return Result;}
            if(Freeze!=null)
            {
                double held=Freeze.Step(wall,TimeLeft,first.Freeze,second.Freeze);
                if(Freeze.Started)Emit("timeFreeze",Freeze.Owner);
                TimeLeft=Math.Max(0,TimeLeft-(wall-held));
            }
            if(Phase==RailPhase.Boarding)Board(dt);else Drive(dt);
            if(Result==Outcome.Playing&&Freeze!=null&&TimeLeft==0&&Pending==Outcome.Playing&&(Endless||!Stopped))
                Finish(Outcome.Lost,"timeout");
            return Result;
        }
    }
}
