using System;
using System.Collections.Generic;
using System.Globalization;
using RoR2.ConVar;
using BepInEx.Configuration;
using UnityEngine;
using RoR2;

namespace Doomfist
{
    internal static class SkillAudio
    {
        sealed class Slot
        {
            internal readonly WaveVoice player=new WaveVoice();
            internal Actor owner;
            internal int channel;
            internal string key,layer;
            internal float lastUse,gain;
            internal bool personal,own;
            internal Vector3? source;
        }
        internal static ConfigEntry<float> Volume;
        static readonly List<Slot> voices=new List<Slot>();
        static float retry;
        static BaseConVar master,sfx;
        static float gameGain,nextRead;
        // WinMM bypasses Wwise. Read the live percentages, including changes
        // made in the paused settings menu, once for all active voices.
        static float Percent(BaseConVar variable)
        {
            if(variable==null) return 0;
            var raw=variable.GetString();
            if(!float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out float value) &&
               !float.TryParse(raw,NumberStyles.Float,CultureInfo.CurrentCulture,out value)) return 0;
            return float.IsNaN(value) || float.IsInfinity(value) ? 0 : value;
        }
        static float GameVolume()
        {
            float now=Time.realtimeSinceStartup;
            if(now<nextRead) return gameGain;
            nextRead=now+.05f;
            var console=RoR2.Console.instance;
            if(!console) return gameGain=0;
            master=master ?? console.FindConVar("volume_master");
            sfx=sfx ?? console.FindConVar("volume_sfx");
            return gameGain=Rules.GameGain(Percent(master),Percent(sfx));
        }
        static bool logged;
        static void Failed(Exception ex)
        {
            Debug.LogWarning("[Doomfist] Skill audio unavailable. "+ex.Message);
            retry=Time.realtimeSinceStartup+10;
            Close();
        }
        // Simulation authority can belong to the host. Only a body actually
        // controlled by a local user gets the unattenuated first-person mix.
        static float Mix(Actor owner,Vector3? fixedPoint,bool personal,out bool own)
        {
            own=false;
            var body=owner ? owner.SoundBody : null;
            if(!body) return 0;
            float nearest=float.PositiveInfinity;
            var point=fixedPoint ?? body.transform.position;
            foreach(var user in LocalUserManager.readOnlyLocalUsersList)
            {
                var listener=user.cachedBody;
                if(listener==body) { own=true; break; }
                if(personal) continue;
                Vector3 ear;
                if(listener && listener.healthComponent && listener.healthComponent.alive)
                    ear=listener.transform.position;
                else
                {
                    var rig=user.cameraRigController;
                    if(!rig || !rig.sceneCam || !rig.sceneCam.isActiveAndEnabled) continue;
                    ear=rig.sceneCam.transform.position;
                }
                nearest=Mathf.Min(nearest,Vector3.Distance(ear,point));
            }
            return Rules.VoiceGain(own,personal,nearest)*Rules.SkillGain*Mathf.Clamp01(Volume.Value)*GameVolume();
        }
        internal static void Play(Actor owner,string key,int channel,float gain,Vector3? source=null,bool personal=false,
            string layer=null,float rate=1,float elapsed=0)
        {
            if(Application.isBatchMode || Application.platform!=RuntimePlatform.WindowsPlayer ||
               Time.realtimeSinceStartup<retry || Volume==null || !Assets.Sounds.TryGetValue(key,out var pcm)) return;
            try
            {
                Slot slot=null;
                foreach(var voice in voices)
                {
                    if(channel!=0 && voice.owner==owner && voice.channel==channel)
                    {
                        if(voice.key==key && voice.layer==layer && voice.player.Busy)
                        {
                            voice.gain=gain;
                            return;
                        }
                        slot=voice;
                        break;
                    }
                    if(slot==null && !voice.player.Busy) slot=voice;
                }
                float level=gain*Mix(owner,source,personal,out bool own);
                if(level<=.0001f) return;
                if(slot==null)
                {
                    if(voices.Count>=16) return;
                    voices.Add(slot=new Slot());
                }
                short[] extra=null;
                if(layer!=null) Assets.Sounds.TryGetValue(layer,out extra);
                slot.player.Play(new SkillTrack(pcm,level,channel!=0,extra,rate,elapsed),level);
                slot.layer=layer;
                slot.own=own;
                slot.personal=personal;
                slot.source=source;
                slot.gain=gain;
                slot.owner=owner;
                slot.channel=channel;
                slot.key=key;
                slot.lastUse=Time.realtimeSinceStartup;
                if(!logged)
                {
                    logged=true;
                    Debug.Log("[Doomfist] Windows skill audio started, "+Assets.Sounds.Count+" samples.");
                }
            }
            catch(Exception ex) { Failed(ex); }
        }
        internal static void Stop(Actor owner,int channel)
        {
            try
            {
                foreach(var slot in voices)
                    if(slot.owner==owner && (channel<0 || channel==slot.channel))
                    {
                        slot.player.Stop();
                        slot.owner=null;
                    }
            }
            catch(Exception ex) { Failed(ex); }
        }
        internal static void Update()
        {
            try
            {
                for(int i=voices.Count-1;i>=0;i--)
                {
                    var slot=voices[i];
                    if(slot.player.Busy)
                    {
                        float level=slot.gain*Mix(slot.owner,slot.source,slot.personal,out bool own);
                        if(level<=.0001f || slot.own!=own)
                        {
                            slot.player.Stop();
                            slot.owner=null;
                            continue;
                        }
                        bool paused=Time.timeScale==0 || !Application.isFocused;
                        slot.player.Pause(paused);
                        if(!paused) slot.player.Pump(level);
                    }
                    else if(Time.realtimeSinceStartup-slot.lastUse>8)
                    {
                        slot.player.Dispose();
                        voices.RemoveAt(i);
                    }
                }
            }
            catch(Exception ex) { Failed(ex); }
        }
        internal static void Close()
        {
            foreach(var slot in voices)
            {
                try { slot.player.Dispose(); }
                catch(Exception ex) { Debug.LogWarning("[Doomfist] "+ex.Message); }
            }
            voices.Clear();
        }
    }
}
