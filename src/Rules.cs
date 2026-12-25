using System;

namespace Doomfist
{
    internal static class Rules
    {
        public const float WarningTime=.5f, FallTime=.2f, PunchRecovery=.3f, AirAcceleration=33.6f;
        internal const float GuardEnter=.4f, GuardHold=3f, GuardLower=GuardHold, GuardEnd=GuardLower+.5f;
        internal const float GuardCooldown=10, HasteDuration=8, HasteRate=1.3f;
        internal static float GuardFactor(float dot) => dot>0?.1f:.25f;
        internal struct BlockMeter
        {
            internal float DamageFraction { get; private set; }
            internal bool Full { get; private set; }
            internal static float Progress(float age,float fraction) =>
                Unit(Math.Min(GuardHold,age)*.2f+fraction);
            internal bool Advance(float age,float damage,float maxHealth)
            {
                if(Full) return false;
                if(maxHealth>0 && damage>0) DamageFraction=Unit(DamageFraction+damage/(maxHealth*.2f));
                Full=Progress(age,DamageFraction)>=.999999f;
                return Full;
            }
        }
        internal const int RippleLimit=3;
        internal const float RippleLife=.42f;
        internal struct GuardGate
        {
            float next;
            internal bool Accept(float age)
            {
                if(age<0 || age>=GuardLower || age<next) return false;
                next=age+.15f;
                return true;
            }
        }
        // Refill toggles on every full block, even if both charges were already stored.
        // Restoring buffs on a new stage does not toggle it.
        internal struct OverloadAudio
        {
            bool known,last,pending;
            float cue,previous,fade,duck;
            internal float Gain { get; private set; }
            internal bool Tick(float now,bool refill,bool stored,bool punching)
            {
                if(known && refill!=last)
                {
                    pending=true;
                    cue=now+.052f;
                }
                last=refill;
                known=true;
                float dt=Math.Max(0,now-previous);
                previous=now;
                fade=stored ? Unit(fade+dt/.08f) : 0;
                duck=stored ? Unit(duck+(punching ? dt/.18f : -dt/.4f)) : 0;
                Gain=Ease(fade)*(1-.73f*Ease(duck));
                if(!pending || now<cue) return false;
                pending=false;
                return true;
            }
        }
        internal const float HearingRange=55f;
        internal static float VoiceGain(bool own,bool personal,float distance)
        {
            if(own) return 1;
            if(personal || !(distance<HearingRange)) return 0;
            float fade=Unit(1-distance/HearingRange);
            return .55f*fade*fade;
        }
        public const float SkillGain=1.3574925f;
        internal static float GameGain(float master,float effects) =>
            Unit(master/100f)*Unit(effects/100f);
        internal const float AimDuration=4, ClimbLimit=50;
        internal const int AmmoSlots=4;
        internal static int VisibleAmmo(int stock) => Math.Max(0,Math.Min(AmmoSlots,stock));
        internal static float AimLeft(float elapsed) => Math.Max(0,Math.Min(AimDuration,AimDuration-elapsed));
        internal struct Climb
        {
            bool held;
            float ceiling;
            internal float ProbeHeight(float ground,bool high)
            {
                if(high && !held) ceiling=ground+ClimbLimit;
                held=high;
                // The cap stays relative to the first ledge for the entire press.
                return high ? Math.Min(ground+ClimbLimit,ceiling) : ground+.75f;
            }
        }
        internal struct StrikeLook
        {
            internal float Pitch,Yaw;
            internal void Turn(float horizontal,float vertical)
            {
                Yaw=(Yaw+horizontal)%360f;
                Pitch=Math.Max(-70,Math.Min(87,Pitch-vertical));
            }
        }
        internal const float PunchDelay=.15f;
        internal struct PunchTiming
        {
            bool direct,wall;
            internal bool TakeDirect(float elapsed,bool collision)
            {
                if(direct || (!collision && elapsed+.000001f<PunchDelay)) return false;
                direct=true;
                return true;
            }
            internal bool TakeWall()
            {
                if(wall) return false;
                wall=true;
                return true;
            }
        }
        public const float PulsePeriod=1.15f;
        public static float PulseRadius(float phase) => Inner+(Outer-Inner)*Unit(phase);
        public static int PunchSound(bool enemy,bool wall,Random random)
            => enemy ? random.Next(3) : wall ? 3+random.Next(4) : -1;
        public const float StopDuration=40f/60;
        public static float RunWeight(float seconds) => 1-Ease(seconds/.15f);
        public static float BrakeWeight(float seconds) => 1-Ease((seconds-.44f)/(StopDuration-.44f));
        static float Ease(float x)
        {
            x=Unit(x);
            return x*x*(3-2*x);
        }
        // A falling clip has its own clock. A small change of sign at the apex
        // must not alternate between the rise and descent poses.
        internal struct AirPose
        {
            internal float Rise, Fall, Blend;
            bool descending;
            internal void Advance(float vertical,float dt)
            {
                if(vertical<-.1f) descending=true;
                else if(vertical>.5f) descending=false;
                if(!descending && Blend>=1) Rise=0;
                Rise=Math.Min(38,Rise+dt*60);
                if(descending)
                {
                    Fall=Math.Min(12,Fall+dt*60);
                    Blend=Unit(Blend+dt/.1f);
                }
                else
                {
                    Blend=Unit(Blend-dt/.1f);
                    if(Blend==0) Fall=0;
                }
            }
        }
        internal static float LeapRise(float age,float rate)
        {
            float speed=Math.Max(1,rate);
            float loopTime=age*60-48/speed;
            return loopTime<0 ? age*60*speed : 48+loopTime%40;
        }
        // Frames 48 and 88 are the same pose. A loop wrap must never
        // run backwards through the intervening frames.
        internal static float LeapFrame(float from,float to,float alpha)
        {
            if(from>=80 && from<88 && to>=48 && to<56)
            {
                float f=from+(40+to-from)*alpha;
                return f>=88?f-40:f;
            }
            return from+(to-from)*alpha;
        }
        public const float ReloadDelay=.5f;
        public static float Descent(float age) => Unit((age-WarningTime)/FallTime);
        public static bool CanBlendToMovement(bool punch,float elapsed) => !punch || elapsed>=PunchRecovery;
        public const int Pellets=11;
        public const float CannonRange=150;
        static readonly double Spread=Math.Tan(5*Math.PI/180);
        // Uniform area in the original 5 degree cone. Each peer uses the same shot seed.
        public static void PelletOffset(Random random,int index,out float x,out float y)
        {
            if(index==0) { x=y=0; return; }
            double a=random.NextDouble()*2*Math.PI;
            double r=Math.Sqrt(random.NextDouble())*Spread;
            x=(float)(r*Math.Cos(a));
            y=(float)(r*Math.Sin(a));
        }
        public const float LaunchSpeed=6.5f*1.3f, LeapSpeed=36.4f, MinLeap=.5f;
        internal const float SlamArmorReduction=50, SlamDebuffDuration=5, SlamSlowMultiplier=.6f;
        internal static float SuperPunchCrit(float crit) => Math.Max(0,Math.Min(100,crit+50));
        internal static float Takeoff(bool super) => LeapSpeed*(super?1.3f:1);
        internal static float WaveSpan(bool super) => super?360:WaveDegrees;
        internal static float KnockScale(bool super,bool anchored,bool large,bool teleporter,bool story)
            => anchored ? 0 : !super ? (large || teleporter || story ? 0 : 1) : story ? .25f : teleporter ? .5f : 1;
        public const float StepUp=.65f, StepDown=.34f, DashSegment=.30f;
        internal const float WaveRise=3f;
        internal static bool WaveStep(float delta) => Math.Abs(delta)<=WaveRise+.0001f;
        // For a unit direction and normal, -dot is the sine of the angle
        // into the surface. A downhill shot may be steep in world space.
        static readonly float MaxEntry=(float)Math.Sin(40*Math.PI/180);
        internal static bool CanSkim(float normalY,float dot) =>
            Walkable(normalY) && -dot<=MaxEntry+.00001f;
        internal static float GroundCorrection(bool super,float rise,float clearance)
        {
            // For a 3D punch, only lift out of terrain. Never pull an upward shot back down.
            float lift=rise-clearance;
            return super ? Math.Max(0,lift) : Math.Max(-StepDown,Math.Min(rise,lift));
        }
        public static bool Walkable(float normalY) => normalY>=.7071f;
        public const float WaveRadius = 28.6f, WaveDegrees = 100, WaveSpeed = 80;
        public const float Inner = 8, Outer = 25, WallWindow = .5f;
        public static float Unit(float t) => Math.Max(0, Math.Min(1, t));
        public static float Growth(float m, float limit) =>
            m < 1 ? .5f + .5f * Math.Max(m, 0) : 1 + (limit - 1) * ((m - 1) / (m + 1));
        public static float Reload(float scale,float flat) => Math.Max(.02f,.5f*scale-flat);
        public static float Pellet(float metres) => .6f * (1 - .75f * Unit((metres - 15) / 30));
        public static float EarlyImpact(float contact) => Math.Max(MinLeap,contact+.14f);
        // A state transition and the first dash step can share one physics tick.
        // Keep the completed motor segment for that tick and present the queued
        // dash endpoint on the following tick, including the handoff to KCC.
        internal struct DashSamples<T>
        {
            internal T From,To,Latest;
            double stamp;
            internal void Begin(double tick,T from,T origin)
            {
                stamp=tick;
                From=from;
                To=Latest=origin;
            }
            internal void Push(double tick,T position)
            {
                if(tick!=stamp)
                {
                    From=To;
                    To=Latest;
                    stamp=tick;
                }
                Latest=position;
            }
            internal T Handoff(double tick) => tick==stamp ? From : To;
        }
        internal static void AirInput(float right,float forward,float headingX,float headingZ,
                                      out float x,out float z,bool forwardHeld=false)
        {
            if(forwardHeld || forward>0)
            {
                x=z=0;
                return;
            }
            float length=(float)Math.Sqrt(Math.Max(1,right*right+forward*forward));
            x=(right*headingZ+forward*headingX)/length;
            z=(forward*headingZ-right*headingX)/length;
        }

        internal static float FollowWeight(float dt) => (float)Math.Exp(-dt/.028f);
        internal static float FrameFraction(double now,double tick,float dt) =>
            dt>0 ? Unit((float)((now-tick)/dt)) : 1;
        internal const float SlamDelay=.1f;
        internal static bool SlamDue(float now,float contact) => now-contact>=SlamDelay-.000001f;
        public static float Slam(float t) => (6 + 12 * Unit(t / 2)) * .75f;
        public static float Gravity(float t) => .65f + 2.35f * (float)Math.Pow(Unit(t / 2), 1.5);
        public static float Front(float t) => Math.Min(WaveRadius, t * WaveSpeed);
        // Both skills use positive stat bonuses without the movement curve's soft cap.
        static float PunchStatBonus(float attackSpeed,float movement) =>
            Math.Max(0,attackSpeed-1) + .5f*Math.Max(0,movement-1);
        internal static float MeteorScale(float attackSpeed,float movement) =>
            1 + .75f*PunchStatBonus(attackSpeed,movement);
        public static float Meteor(float distance) => distance <= Inner ? 100 : distance <= Outer ? 50 : 0;
        public static float Barrier(int hits) => .05f * Math.Min(8, hits);

        // TurnYaw.csv has 40 frames of rotation and 20 frames of settling.
        // Feed in the total error from the planted feet, not the frame delta.
        internal struct Pivot
        {
            public float Frame {get; private set;}
            int sign;
            public bool Active => sign!=0;
            public bool Left => sign<0;
            public float Advance(float error,float dt)
            {
                if(Math.Abs(error)>=28 && (!Active || Frame>=40 || error*sign<0))
                {
                    sign=Math.Sign(error);
                    Frame=0;
                }
                if(!Active) return 0;
                float from=Frame;
                Frame=Math.Min(60,Frame+dt*105);
                if(Frame>=60) sign=0;
                if(from>=40 || error*sign<0) return 0;
                float fraction=Unit((Frame-from)/(40-from));
                return Math.Sign(error)*Math.Min(Math.Abs(error)*fraction,3*(Frame-from));
            }
        }

        internal readonly struct Punch
        {
            public readonly bool Blue,Overcharged;
            public readonly float Speed, Distance, Direct, Length, EndWidth, Height, Knock, KnockDistance, Damage, Wall;
            public float Stun => Blue ? 1.5f : 1;
            public float Extra => Overcharged ? 1.5f : Blue ? 2 : 1;
            public Punch(bool blue, float fraction, float movement,bool overcharged=false,float attackSpeed=1f)
            {
                Overcharged=overcharged;
                Blue=blue=blue || overcharged;
                float t = Unit(fraction);
                // Overcharge uses the base punch's travel time even if blue is stored.
                bool blueTravel = blue && !overcharged;
                Speed = (blueTravel ? 35 : 25) * (1 + t) * Growth(movement, 3);
                Distance = (blueTravel ? 12 + 23 * t : 8 + 17 * t) * Growth(movement, 2);
                if (overcharged)
                {
                    float duration = Distance / Speed + .5f;
                    Speed *= 1.5f;
                    Distance = Speed * duration;
                }
                Direct = blue ? 3 : 2.25f;
                Length = blue ? 27 : 18;
                EndWidth = blue ? 24 : 15;
                Height = blue ? 9 : 6;
                KnockDistance = overcharged ? 48 : blue ? 36 : 24;
                Knock = KnockDistance * (1 + t);
                float boost = overcharged ? 2f : blue ? 1.5f : 1;
                float stats = 1 + PunchStatBonus(attackSpeed,movement);
                float scale = .75f * 1.10f * boost * stats;
                Damage = (6 + 10 * t) * scale;
                Wall = (2 + 4 * t) * scale;
            }
            public float HalfWidth(float z) => Direct + (.5f * EndWidth - Direct) * z / Length;
            public bool Contains(float x, float y, float z) =>
                z >= 0 && z <= Length && Math.Abs(y) <= Height && Math.Abs(x) <= HalfWidth(z);
        }
    }
}
