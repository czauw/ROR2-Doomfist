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
    static void AudioChecks()
    {
        var cue=new Rules.OverloadAudio();
        // Stage restore and consuming one of the two charges must not retrigger.
        Expect(cue.Tick(0,false,true,false)?1:0,0);
        Expect(cue.Tick(.1f,false,true,false)?1:0,0);
        Expect(cue.Gain,1);
        Expect(cue.Tick(.3f,false,true,true)?1:0,0);
        Expect(cue.Gain,.27f);
        Expect(cue.Tick(.8f,false,true,false)?1:0,0);
        Expect(cue.Gain,1);
        foreach(bool signal in new[]{true,false})
        {
            float start=signal ? 1 : 5;
            Expect(cue.Tick(start,signal,true,false)?1:0,0);
            Expect(cue.Tick(start+.04f,signal,true,false)?1:0,0);
            Expect(cue.Tick(start+.06f,signal,true,false)?1:0,1);
            Expect(cue.Tick(start+.2f,signal,true,false)?1:0,0);
        }
        cue.Tick(6,false,false,false);
        Expect(cue.Gain,0);

        short[] dry={1,2,3}, layer={10,20,30,40,50};
        short[] output=new short[4];
        var track=new SkillTrack(dry,1,false);
        Expect(track.Fill(output,1),3);
        for(int i=0;i<3;i++) Expect(output[i],dry[i]);
        Expect(track.Fill(output,1),0);
        track=new SkillTrack(dry,1,false,layer);
        Expect(track.Fill(output,1),4);
        Expect(output[0],11);
        Expect(output[3],40);
        Expect(track.Fill(output,1),1);
        Expect(output[0],50);
        Expect(track.Fill(output,1),0);
        // Charge scales with attack speed, without changing or repeating the base.
        track=new SkillTrack(dry,1,true,layer,1.5f);
        Expect(track.Fill(output,1),4);
        Expect(output[0],11);
        Expect(output[1],27);
        Expect(output[2],43);
        Expect(output[3],26);
        Expect(track.Fill(output,1),4);
        Expect(output[0],2);
        track=new SkillTrack(dry,1,true,layer,2,2f/48000);
        track.Fill(output,1);
        Expect(output[0],31);
        Expect(output[1],52);
        Expect(output[2],3);
        var peaks=new short[]{32000,-32000};
        track=new SkillTrack(peaks,1,false,peaks);
        Expect(track.Fill(output,1),2);
        if(output[0]<=27000 || output[0]>=32767 || output[1]!=-output[0])
            throw new Exception("Layered transient exceeded headroom");
    }
    static void Main()
    {
        AudioChecks();
        var meter=new Rules.BlockMeter();
        Expect(Rules.BlockMeter.Progress(3,0),.6f);
        Expect(Rules.GuardFactor(1),.1f);
        Expect(Rules.GuardFactor(-1),.25f);
        if(meter.Advance(.5f,75,1000) || meter.Advance(1,45,1000) ||
            !meter.Advance(2,0,1000) || !meter.Full || meter.Advance(2.1f,500,1000))
            throw new Exception("Mixed charge or repeated payout");
        meter=default;
        if(!meter.Advance(0,20,100) || meter.Advance(0,20,100))
            throw new Exception("Single-hit block payout");
        Expect(Rules.Takeoff(true),47.32f);
        Expect(Rules.SlamArmorReduction,50);
        Expect(Rules.SlamDebuffDuration,5);
        Expect(Rules.SlamSlowMultiplier,.6f);
        foreach(var sample in new[]{(0f,50f),(1f,51f),(25f,75f),(50f,100f),(75f,100f),(150f,100f),(-75f,0f)})
            Expect(Rules.SuperPunchCrit(sample.Item1),sample.Item2);
        Expect(Rules.WaveSpan(true),360);
        Expect(Rules.WaveSpan(false),100);
        Expect(Rules.KnockScale(false,false,true,false,false),0);
        Expect(Rules.KnockScale(true,false,true,false,false),1);
        Expect(Rules.KnockScale(true,false,true,true,false),.5f);
        Expect(Rules.KnockScale(true,false,true,true,true),.25f);
        Expect(Rules.KnockScale(true,true,true,true,true),0);
        foreach(float charge in new[]{0,.5f,1})
        {
            var normal=new Rules.Punch(false,charge,1);
            var boosted=new Rules.Punch(true,charge,1);
            var super=new Rules.Punch(false,charge,1,true);
            Expect(super.Speed,normal.Speed*1.5f);
            Expect(super.Distance/super.Speed,normal.Distance/normal.Speed+.5f);
            Expect(super.Knock,normal.Knock*2);
            Expect(super.KnockDistance,normal.KnockDistance*2);
            Expect(super.Stun,normal.Stun*1.5f);
            Expect(super.Extra,normal.Extra*1.5f);
            Expect(super.Damage,normal.Damage*2);
            Expect(super.Wall,normal.Wall*2);
            Expect(super.EndWidth,boosted.EndWidth);
            Expect(super.Length,boosted.Length);
        }
        var fullSuper=new Rules.Punch(false,1,1,true);
        Expect(fullSuper.Distance,75);
        Expect(fullSuper.Damage,26.4f);
        Expect(fullSuper.Wall,9.9f);
        foreach(var sample in new[]{(1.01f,1f,1.01f),(1f,1.01f,1.005f),(1.2f,1.4f,1.4f),
            (.6f,.4f,1f),(.5f,1.2f,1.1f),(1.5f,.7f,1.5f),(3f,4f,4.5f)})
        foreach(var mode in new[]{(false,false,1f),(true,false,1.5f),(false,true,2f),(true,true,2f)})
        {
            var punch=new Rules.Punch(mode.Item1,.5f,sample.Item2,mode.Item2,sample.Item1);
            Expect(punch.Damage,9.075f*mode.Item3*sample.Item3);
            Expect(punch.Wall,3.3f*mode.Item3*sample.Item3);
        }
        foreach(float movement in new[]{.5f,1f,1.8f,4f})
        foreach(float charge in new[]{0,.35f,1f})
        {
            var normal=new Rules.Punch(false,charge,movement);
            var stacked=new Rules.Punch(true,charge,movement,true);
            Expect(stacked.Speed/normal.Speed,1.5f);
            Expect(stacked.Distance/stacked.Speed-normal.Distance/normal.Speed,.5f);
        }
        var gate=new Rules.GuardGate();
        var active=new System.Collections.Generic.Queue<float>();
        int peak=0;
        for(int i=0;i<4000;i++)
        {
            float now=i*.001f;
            if(!gate.Accept(now)) continue;
            if(now<0 || now>=Rules.GuardHold || gate.Accept(now)) throw new Exception("Invalid guard hit");
            while(active.Count>0 && now-active.Peek()>=Rules.RippleLife) active.Dequeue();
            active.Enqueue(now);
            peak=Math.Max(peak,active.Count);
        }
        Expect(peak,Rules.RippleLimit);
        // All eight keys and neutral, relative to the current camera yaw.
        for(int yaw=0;yaw<360;yaw+=15)
        {
            float radians=yaw*(float)Math.PI/180;
            float viewX=(float)Math.Sin(radians),viewZ=(float)Math.Cos(radians);
            for(int right=-1;right<=1;right++)
            for(int forward=-1;forward<=1;forward++)
            {
                Rules.AirInput(right,forward,viewX,viewZ,out float x,out float z);
                if(forward>0)
                {
                    Expect(x,0);
                    Expect(z,0);
                }
                else
                {
                    float scale=right==0 || forward==0 ? 1 : .7071068f;
                    Expect(x*viewX+z*viewZ,forward*scale);
                    Expect(x*viewZ-z*viewX,right*scale);
                }
            }
        }
        // Opposing keys must not turn W+S+A or W+S+D into a strafe.
        foreach(int right in new[]{-1,0,1})
        foreach(int axis in new[]{-1,0,1})
        {
            Rules.AirInput(right,axis,0,1,out float x,out float z,forwardHeld:true);
            Expect(x,0);
            Expect(z,0);
        }
        // Partial stick deflections preserve strafing and reject even slight forward input.
        foreach(var sample in new[]{
            (.3f,.4f,0f,1f,0f,0f), (-.3f,-.4f,0f,1f,-.3f,-.4f),
            (.3f,-.4f,1f,0f,-.4f,-.3f), (0f,-1f,0f,-1f,0f,1f),
            (.8f,-.001f,0f,1f,.8f,-.001f), (.8f,1e-7f,0f,1f,0f,0f),
            (.8f,0f,0f,1f,.8f,0f), (-.4f,0f,1f,0f,0f,.4f)})
        {
            Rules.AirInput(sample.Item1,sample.Item2,sample.Item3,sample.Item4,out float x,out float z);
            Expect(x,sample.Item5);
            Expect(z,sample.Item6);
        }
        foreach(bool superLeap in new[]{false,true})
        {
            float angle=25*(float)Math.PI/180, dt=.02f;
            float speed=Rules.Takeoff(superLeap)*(float)Math.Cos(angle);
            Rules.AirInput(1,1,0,1,out float side,out float ahead);
            Expect(side,0);
            foreach(float initial in new[]{speed,speed+40,0,-speed})
                Expect(initial+ahead*Rules.AirAcceleration*dt,initial);
            float vertical=Rules.Takeoff(superLeap)*(float)Math.Sin(angle),height=0;
            for(int tick=1;tick<=250;tick++)
            {
                Rules.AirInput(0,-1,0,1,out side,out float back);
                speed+=back*Rules.AirAcceleration*dt;
                vertical-=30*dt*Rules.Gravity(tick*dt);
                height+=vertical*dt;
                if(height<=0) break;
            }
            if(speed>=0) throw new Exception("Slam did not reverse before landing");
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
        Expect(Rules.SkillGain*.65f,.882370125f);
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
            Expect(tap.Damage,blue?7.425f:4.95f);
            Expect(tap.Wall,blue?2.475f:1.65f);
            Expect(tap.Distance,blue?12:8);
            Expect(full.Damage,blue?19.8f:13.2f);
            Expect(full.Wall,blue?7.425f:4.95f);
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
            Expect(fast.Damage,full.Damage*2);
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
        // Aiming 10 degrees below horizontal on a 15 degree ramp should
        // advance to the ramp height; aiming above it must not snap down.
        foreach(float pitch in new[]{-10f,0,5,30})
        {
            float aimY=(float)Math.Sin(pitch*Math.PI/180);
            if(!Rules.CanSkim(.9659258f,(float)Math.Sin((pitch-15)*Math.PI/180)))
                throw new Exception("Shallow aim blocked");
            float dy=Rules.DashSegment*aimY;
            float floor=(float)(Rules.DashSegment*Math.Cos(pitch*Math.PI/180)*Math.Tan(Math.PI/12));
            float resolved=dy+Rules.GroundCorrection(true,.65f,.65f+dy-floor);
            Expect(resolved,Math.Max(dy,floor));
        }
        // Aim 55 degrees down onto a 30 degree downhill ramp, then at flat ground.
        if(!Rules.CanSkim(.8660254f,-.4226183f) || Rules.CanSkim(1,-.819152f) ||
            Rules.CanSkim(1,-1) || Rules.CanSkim(.1f,-.2f) || !Rules.CanSkim(1,-.5f))
            throw new Exception("Slope, dive or wall misclassified");
        // A 3 m platform and the drop behind it must both pass.
        foreach(float step in new[]{-3f,-2.95f,0f,2.95f,3f})
            Expect(Rules.WaveStep(step)?1:0,1);
        foreach(float step in new[]{-3.01f,3.01f,4f})
            Expect(Rules.WaveStep(step)?1:0,0);
        Expect(Rules.GroundCorrection(false,.65f,.85f),-.2f);
        Expect(Rules.LeapSpeed,28*1.3f);
        Expect(Rules.EarlyImpact(.1f),.5f);
        Expect(Rules.EarlyImpact(.46f),.6f);
        Expect(Rules.LaunchSpeed,5*1.3f*1.3f);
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
        Expect(Rules.Slam(0),4.5f);
        Expect(Rules.Slam(.5f),6.75f);
        Expect(Rules.Slam(2),13.5f);
        Expect(Rules.Slam(4),13.5f);
        Expect(Rules.Gravity(0),.65f);
        Expect(Rules.Gravity(.5f),.94375f);
        Expect(Rules.Gravity(2),3);
        Expect(Rules.Front(.1f),8);
        Expect(Rules.Front(.275f),22);
        Expect(Rules.Front(.35f),28);
        Expect(Rules.Front(.3575f),28.6f);
        Expect(Rules.Front(1),22*1.3f);
        // Meteor inherits 75% of the bonus only, with identical scaling in both rings.
        foreach(var sample in new[]{(1f,1f,1f),(1.01f,1f,1.0075f),(1f,1.01f,1.00375f),
            (1.2f,1.4f,1.3f),(.6f,.4f,1f),(.5f,1.2f,1.075f),(1.5f,.7f,1.375f),(3f,4f,3.625f)})
        {
            float scale=Rules.MeteorScale(sample.Item1,sample.Item2);
            Expect(scale,sample.Item3);
            Expect(Rules.Meteor(0)*scale,100*sample.Item3);
            Expect(Rules.Meteor(8)*scale,100*sample.Item3);
            Expect(Rules.Meteor(8.001f)*scale,50*sample.Item3);
            Expect(Rules.Meteor(25)*scale,50*sample.Item3);
            Expect(Rules.Meteor(25.001f)*scale,0);
        }
        Console.WriteLine($"{checkedValues} numerical assertions and both trapezoids passed");
    }
}
