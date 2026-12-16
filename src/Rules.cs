using System;

namespace Doomfist
{
    internal static class Rules
    {
        public const float WarningTime=.5f, FallTime=.2f, PunchRecovery=.3f, AirAcceleration=33.6f;
        internal const float HearingRange=55f;
        internal static float VoiceGain(bool own,bool personal,float distance)
        {
            if(own) return 1;
            if(personal || !(distance<HearingRange)) return 0;
            float fade=Unit(1-distance/HearingRange);
            return .55f*fade*fade;
        }
        public const float SkillGain=.7f*.8f*.85f*.75f;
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
        public const float LaunchSpeed=6.5f, LeapSpeed=36.4f, MinLeap=.5f;
        public const float StepUp=.65f, StepDown=.34f, DashSegment=.30f;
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
        // Suppress only the component along the current horizontal velocity.
        internal static void Steer(ref float x,ref float z,float vx,float vz)
        {
            float speed2=vx*vx+vz*vz;
            float dot=x*vx+z*vz;
            if(dot<=0 || speed2<.000001f) return;
            float forward=dot/speed2;
            x-=forward*vx;
            z-=forward*vz;
        }

        internal static float FollowWeight(float dt) => (float)Math.Exp(-dt/.028f);
        internal static float FrameFraction(double now,double tick,float dt) =>
            dt>0 ? Unit((float)((now-tick)/dt)) : 1;
        internal const float SlamDelay=.1f;
        internal static bool SlamDue(float now,float contact) => now-contact>=SlamDelay-.000001f;
        public static float Slam(float t) => 6 + 12 * Unit(t / 2);
        public static float Gravity(float t) => .65f + 2.35f * (float)Math.Pow(Unit(t / 2), 1.5);
        public static float Front(float t) => Math.Min(WaveRadius, t * WaveSpeed);
        public static float Meteor(float distance) => distance <= Inner ? 40 : distance <= Outer ? 16 : 0;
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
            public readonly bool Blue;
            public readonly float Speed, Distance, Direct, Length, EndWidth, Height, Knock, KnockDistance, Damage, Wall;
            public float Stun => Blue ? 1.5f : 1;
            public float Extra => Blue ? 2 : 1;
            public Punch(bool blue, float fraction, float movement)
            {
                Blue = blue;
                float t = Unit(fraction);
                Speed = (blue ? 35 : 25) * (1 + t) * Growth(movement, 3);
                Distance = (blue ? 12 + 23 * t : 8 + 17 * t) * Growth(movement, 2);
                Direct = blue ? 3 : 2.25f;
                Length = blue ? 27 : 18;
                EndWidth = blue ? 24 : 15;
                Height = blue ? 9 : 6;
                KnockDistance = blue ? 36 : 24;
                Knock = KnockDistance * (1 + t);
                Damage = (6 + 10 * t) * (blue ? 1.5f : 1);
                Wall = (2 + 4 * t) * (blue ? 1.5f : 1);
            }
            public float HalfWidth(float z) => Direct + (.5f * EndWidth - Direct) * z / Length;
            public bool Contains(float x, float y, float z) =>
                z >= 0 && z <= Length && Math.Abs(y) <= Height && Math.Abs(x) <= HalfWidth(z);
        }
    }
}
