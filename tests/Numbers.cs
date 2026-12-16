using System;
using Doomfist;
class Numbers
{
    static int checkedValues;
    static void Expect(float actual,float expected)
    {
        if(float.IsNaN(actual) || Math.Abs(actual-expected)>.0001f)
            throw new Exception($"expected {expected}, got {actual}");
        checkedValues++;
    }
    static void Main()
    {
        foreach(var sample in new[]{
            (0f,1f,0f,40f,0f,0f), (0f,-1f,0f,40f,0f,-1f),
            (-1f,0f,0f,40f,-1f,0f), (.6f,.8f,0f,40f,.6f,0f),
            (1f,0f,30f,40f,.64f,-.48f)})
        {
            float x=sample.Item1,z=sample.Item2;
            Rules.Steer(ref x,ref z,sample.Item3,sample.Item4);
            Expect(x,sample.Item5);
            Expect(z,sample.Item6);
        }
        var climb=new Rules.Climb();
        Expect(climb.ProbeHeight(-10,true),40);
        Expect(climb.ProbeHeight(23,true),40);
        Expect(climb.ProbeHeight(40,true),40);
        Expect(climb.ProbeHeight(40,false),40.75f);
        Expect(climb.ProbeHeight(40,true),90);
        Expect(climb.ProbeHeight(-20,true),30);
        Expect(Rules.AimLeft(-.1f),4);
        Expect(Rules.AimLeft(3.65f),.35f);
        Expect(Rules.AimLeft(4.1f),0);
        Expect(Rules.VisibleAmmo(0),0);
        Expect(Rules.VisibleAmmo(3),3);
        Expect(Rules.VisibleAmmo(12),4);
        var view=new Rules.StrikeLook {Pitch=55,Yaw=350};
        view.Turn(25,65);
        Expect(view.Yaw,15);
        Expect(view.Pitch,-10);
        view.Turn(-25,200);
        Expect(view.Pitch,-70);
        view.Turn(0,-200);
        Expect(view.Pitch,87);
        foreach(float? collision in new float?[]{null,0,.08f,.15f,.26f})
        {
            var timing=new Rules.PunchTiming();
            int directCount=0,wallCount=0;
            float firstHit=-1;
            for(int ms=0;ms<=500;ms+=10)
            {
                float t=ms/1000f;
                bool wall=collision.HasValue && t>=collision.Value;
                if(timing.TakeDirect(t,wall)) { directCount++; firstHit=t; }
                if(wall && timing.TakeWall()) wallCount++;
            }
            Expect(firstHit,Math.Min(.15f,collision??1));
            Expect(directCount,1);
            Expect(wallCount,collision.HasValue?1:0);
        }
        foreach(int fps in new[]{30,60,90,120,144,240})
        {
            // Model a high-speed 60 m/s entry, four 100 m/s dash ticks
            // and a handoff to airborne travel, four hours into a run.
            var samples=new Rules.DashSamples<float>();
            samples.Begin(14400,0,1.2f);
            for(int i=0;i<4;i++)
            {
                double stamp=14400+i*.02;
                samples.Push(stamp,1.2f+2*(i+1));
                Expect(samples.From,i==0 ? 0 : 1.2f+2*(i-1));
                Expect(samples.To,1.2f+2*i);
                for(int j=0;j<fps*.02;j++)
                {
                    float alpha=Rules.FrameFraction(stamp+(double)j/fps,stamp,.02f);
                    Expect(samples.From+(samples.To-samples.From)*alpha,
                        samples.From+(i==0 ? 60f : 100f)*j/fps);
                }
            }
            Expect(samples.Handoff(14400.08),7.2f);
            Expect(samples.Latest,9.2f);
            // A single 30 cm impulse during steady flight must settle within 0.2 s.
            float shownPosition=0;
            for(int j=1;j<=fps;j++)
            {
                float travel=55f*j/fps;
                float raw=travel+(j==3?.3f:0);
                shownPosition=raw+(shownPosition+55f/fps-raw)*Rules.FollowWeight(1f/fps);
                if(j<3) Expect(shownPosition,travel);
                if(j==3 && Math.Abs(shownPosition-travel)>=.22f) throw new Exception("air jitter impulse");
                if(j>3+fps*.2f && Math.Abs(shownPosition-travel)>.001f) throw new Exception("air follow drift");
            }
            var air=new Rules.AirPose();
            float dt=1f/fps;
            for(int i=0;i<fps;i++) air.Advance(7,dt);
            air.Advance(-1,dt);
            Expect(air.Fall,60*dt);
            air.Advance(.05f,dt);
            Expect(air.Fall,120*dt);
            for(int i=0;i<fps/3;i++) air.Advance(-40,dt);
            Expect(air.Fall,12);
            Expect(air.Blend,1);
            for(int i=0;i<fps/4;i++) air.Advance(15,dt);
            Expect(air.Blend,0);
            Expect(air.Fall,0);
            foreach(float rate in new[]{1f,1.6f,3f})
            {
                float prev=0;
                for(int i=0;i<fps*3;i++)
                {
                    double tick=(double)i/fps*50;
                    int n=(int)tick;
                    float key=Rules.LeapFrame(Rules.LeapRise(n*.02f,rate),
                        Rules.LeapRise((n+1)*.02f,rate),(float)(tick-n));
                    float step=key-prev;
                    if(step< -30) step+=40;
                    if(step<-.001f || step>rate*60*dt+.001f || key<0 || key>=88)
                        throw new Exception($"leap discontinuity at {fps} fps, {rate}x: {prev} to {key}");
                    prev=key;
                }
            }
        }
        Expect(Rules.SkillGain*.65f,.23205f);
        Expect(Rules.GameGain(100,100),1);
        Expect(Rules.GameGain(100,0),0);
        Expect(Rules.GameGain(0,100),0);
        Expect(Rules.GameGain(50,40),.2f);
        Expect(Rules.GameGain(1,100),.01f);
        Expect(Rules.GameGain(200,-1),0);
        Expect(Rules.VoiceGain(true,true,1000),1);
        Expect(Rules.VoiceGain(true,false,1000),1);
        Expect(Rules.VoiceGain(false,true,0),0);
        Expect(Rules.VoiceGain(false,false,0),.55f);
        Expect(Rules.VoiceGain(false,false,55),0);
        Expect(Rules.VoiceGain(false,false,500),0);
        Expect(Rules.VoiceGain(false,false,float.PositiveInfinity),0);
        float lastLevel=1;
        for(int i=0;i<55;i++)
        {
            float level=Rules.VoiceGain(false,false,i);
            if(level<=0 || level>=lastLevel) throw new Exception("remote audio attenuation");
            lastLevel=level;
        }
        var rng=new Random(71);
        var counts=new int[7];
        for(int i=0;i<300;i++)
        {
            int hit=Rules.PunchSound(true,i%2==0,rng);
            int wall=Rules.PunchSound(false,true,rng);
            if(hit<0 || hit>=3 || wall<3 || wall>=7 || Rules.PunchSound(false,false,rng)!=-1)
                throw new Exception("wrong impact sound pool");
            counts[hit]++; counts[wall]++;
        }
        if(Array.Exists(counts,x=>x==0)) throw new Exception("missing impact variant");
        Expect(Rules.RunWeight(0),1);
        Expect(Rules.RunWeight(.15f),0);
        Expect(Rules.BrakeWeight(.3f),1);
        Expect(Rules.BrakeWeight(Rules.StopDuration),0);
        Expect(Rules.PulseRadius(0),8);
        Expect(Rules.PulseRadius(.5f),16.5f);
        Expect(Rules.PulseRadius(1),25);
        Expect(Rules.AirAcceleration,28*1.2f);
        Expect(Rules.WarningTime,.5f);
        Expect(Rules.FallTime,.2f);
        Expect(Rules.Descent(.49f),0);
        Expect(Rules.Descent(.5f),0);
        Expect(Rules.Descent(.6f),.5f);
        Expect(Rules.Descent(.7f),1);
        Expect(Rules.Descent(1.1f),1);
        if(Rules.CanBlendToMovement(true,.2999f) || !Rules.CanBlendToMovement(true,.3f) ||
           !Rules.CanBlendToMovement(false,0)) throw new Exception("recovery timing");
        Expect(Rules.Pellet(0)*Rules.Pellets,6.6f);
        var owner=new Random(786);
        var peer=new Random(786);
        for(int i=0;i<Rules.Pellets;i++)
        {
            Rules.PelletOffset(owner,i,out float x,out float y);
            Rules.PelletOffset(peer,i,out float u,out float v);
            Expect(x,u);
            Expect(y,v);
            double radius=Math.Sqrt(x*x+y*y);
            if((i==0)!=(radius==0) || radius>Math.Tan(5*Math.PI/180))
                throw new Exception("pellet spread");
        }
        Expect(Rules.Pellet(15),.6f);
        Expect(Rules.Pellet(30),.375f);
        Expect(Rules.Pellet(45),.15f);
        Expect(Rules.Pellet(150),.15f);
        Expect(Rules.ReloadDelay+Rules.Reload(1,0),1);
        Expect(Rules.ReloadDelay+Rules.Reload(1,0)*4,2.5f);
        Expect(Rules.Reload(.75f,0),.375f);
        Expect(Rules.Reload(1,.25f),.25f);
        Expect(Rules.Barrier(1)*160,8);
        Expect(Rules.Barrier(8)*160,64);
        Expect(Rules.Barrier(999)*160,64);
        Expect(Rules.Growth(0,3),.5f);
        Expect(Rules.Growth(3,3),2);
        Expect(Rules.Growth(3,2),1.5f);
        Expect(Rules.Growth(1e7f,2.5f),2.5f);
        foreach(bool blue in new[]{false,true})
        {
            var tap=new Rules.Punch(blue,0,1);
            var full=new Rules.Punch(blue,1.3f,1);
            var fast=new Rules.Punch(blue,1,3);
            Expect(tap.Damage,blue?9:6);
            Expect(tap.Wall,blue?3:2);
            Expect(tap.Distance,blue?12:8);
            Expect(full.Damage+full.Wall,blue?33:22);
            Expect(full.Distance/full.Speed,.5f);
            Expect(full.Knock*Rules.WallWindow,full.KnockDistance);
            Expect(full.KnockDistance,blue?36:24);
            Expect(full.Knock,blue?72:48);
            Expect(tap.Knock,blue?36:24);
            Expect(full.Height,blue?9:6);
            Expect(full.Length,blue?27:18);
            Expect(full.HalfWidth(0),blue?3:2.25f);
            Expect(full.HalfWidth(full.Length),blue?12:7.5f);
            Expect(fast.Distance,full.Distance*1.5f);
            Expect(fast.Speed,full.Speed*2);
            Expect(fast.Damage,full.Damage);
            Expect(fast.Length,full.Length);
            if(!full.Contains(full.EndWidth/2,full.Height,full.Length) ||
                full.Contains(0,0,-.1f) || full.Contains(full.Direct+.1f,0,0) ||
                full.Contains(0,full.Height+.1f,1) || full.Contains(0,0,full.Length+.1f))
                throw new Exception("trapezoid boundaries");
        }
        foreach(int sign in new[]{-1,1})
        {
            var turn=new Rules.Pivot();
            for(int i=0;i<28;i++) Expect(turn.Advance(i*sign,1f/60),0);
            float yaw=turn.Advance(28*sign,1f/60);
            if(!turn.Active || turn.Left!=(sign<0)) throw new Exception("pivot direction");
            for(int i=0;i<75;i++) yaw+=turn.Advance(175*sign-yaw,1f/60);
            Expect(yaw,175*sign);
            if(turn.Active) throw new Exception("pivot did not settle");
        }
        if(!Rules.Walkable(.8f) || Rules.Walkable(.4f) || Rules.Walkable(0))
            throw new Exception("ramp and wall classification");
        Expect(Rules.LeapSpeed,28*1.3f);
        Expect(Rules.EarlyImpact(.1f),.5f);
        Expect(Rules.EarlyImpact(.46f),.6f);
        Expect(Rules.LaunchSpeed,5*1.3f);
        // Closest and furthest contacts must each wait their own 100 ms.
        foreach(float step in new[]{.02f,1f/60,1f/30,.016f})
        {
            foreach(int start in new[]{1,(int)Math.Ceiling(Rules.WaveRadius/Rules.WaveSpeed/step)})
            {
                float now=0;
                for(int i=0;i<start;i++) now+=step;
                float contact=now;
                int ticks=0;
                while(!Rules.SlamDue(now,contact) && ticks<20) { now+=step; ticks++; }
                Expect(ticks,(float)Math.Ceiling(.1f/step-.00001f));
                if(now>=.78f) throw new Exception("last target outlives wave");
            }
        }
        Expect(Rules.Slam(0),6);
        Expect(Rules.Slam(.5f),9);
        Expect(Rules.Slam(2),18);
        Expect(Rules.Slam(4),18);
        Expect(Rules.Gravity(0),.65f);
        Expect(Rules.Gravity(.5f),.94375f);
        Expect(Rules.Gravity(2),3);
        Expect(Rules.Front(.1f),8);
        Expect(Rules.Front(.275f),22);
        Expect(Rules.Front(.35f),28);
        Expect(Rules.Front(.3575f),28.6f);
        Expect(Rules.Front(1),22*1.3f);
        Expect(Rules.Meteor(8),40);
        Expect(Rules.Meteor(8.001f),16);
        Expect(Rules.Meteor(25),16);
        Expect(Rules.Meteor(25.001f),0);
        Console.WriteLine($"{checkedValues} numerical assertions and both trapezoids passed");
    }
}
