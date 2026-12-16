using System;
using System.Runtime.InteropServices;

namespace Doomfist
{
    // One reusable WinMM output per overlapping clip. Keep both the header
    // and PCM buffer at stable addresses until the driver releases them.
    internal sealed class WaveVoice : IDisposable
    {
        const string Library="winmm.dll";
        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct Format
        {
            public ushort tag,channels;
            public uint rate,bytes;
            public ushort alignment,bits,extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public IntPtr data;
            public uint length,recorded;
            public UIntPtr user;
            public uint flags,loops;
            public IntPtr next,reserved;
        }
        [DllImport(Library)] static extern uint waveOutOpen(out IntPtr output,uint device,ref Format format,IntPtr callback,IntPtr user,uint flags);
        [DllImport(Library)] static extern uint waveOutPrepareHeader(IntPtr output,IntPtr header,int size);
        [DllImport(Library)] static extern uint waveOutWrite(IntPtr output,IntPtr header,int size);
        [DllImport(Library)] static extern uint waveOutUnprepareHeader(IntPtr output,IntPtr header,int size);
        [DllImport(Library)] static extern uint waveOutReset(IntPtr output);
        [DllImport(Library)] static extern uint waveOutPause(IntPtr output);
        [DllImport(Library)] static extern uint waveOutRestart(IntPtr output);
        [DllImport(Library)] static extern uint waveOutClose(IntPtr output);

        static readonly int Size=Marshal.SizeOf(typeof(Header));
        static readonly int FlagsOffset=Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
        IntPtr output,header,data;
        readonly short[] scaled=new short[Frames];
        bool paused;
        // A short rotating queue applies live game and distance gain without touching
        // the device volume. Only rewrite a block after WinMM returns it.
        const int Blocks=3, Frames=1536;
        int active,next,cursor;
        float previousGain;
        bool looping;
        short[] stream;
        bool Done(IntPtr h) => (Marshal.ReadInt32(h,FlagsOffset)&1)!=0;
        internal bool Busy => active!=0;
        static void Check(uint result)
        {
            if(result!=0) throw new InvalidOperationException("waveOut error "+result);
        }
        internal void Play(short[] pcm,float gain,bool loop)
        {
            Stop();
            if(output==IntPtr.Zero)
            {
                var fmt=new Format{tag=1,channels=1,rate=48000,bytes=96000,alignment=2,bits=16};
                Check(waveOutOpen(out var handle,uint.MaxValue,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
                output=handle;
                header=Marshal.AllocHGlobal(Size*Blocks);
                data=Marshal.AllocHGlobal(Frames*Blocks*2);
            }
            stream=pcm;
            looping=loop;
            previousGain=gain;
            next=cursor=0;
            Pump(gain);
        }
        internal void Pump(float gain)
        {
            if(stream==null) return;
            for(int i=0;i<Blocks;i++)
            {
                int bit=1<<next;
                var h=IntPtr.Add(header,next*Size);
                if((active&bit)!=0)
                {
                    if(!Done(h)) break;
                    Check(waveOutUnprepareHeader(output,h,Size));
                    active&=~bit;
                }
                if(looping || cursor<stream.Length)
                {
                    int n=looping ? Frames : Math.Min(Frames,stream.Length-cursor);
                    var dest=IntPtr.Add(data,next*Frames*2);
                    float slope=(gain-previousGain)/n;
                    for(int j=0;j<n;j++)
                    {
                        scaled[j]=(short)(stream[cursor++]*(previousGain+slope*(j+1)));
                        if(looping && cursor==stream.Length) cursor=0;
                    }
                    previousGain=gain;
                    Marshal.Copy(scaled,0,dest,n);
                    Marshal.StructureToPtr(new Header { data=dest,length=(uint)n*2 },h,false);
                    Check(waveOutPrepareHeader(output,h,Size));
                    active|=bit;
                    Check(waveOutWrite(output,h,Size));
                }
                next=(next+1)%Blocks;
            }
            if(active==0) stream=null;
        }
        internal void Pause(bool value)
        {
            if(active==0 || paused==value) return;
            Check(value?waveOutPause(output):waveOutRestart(output));
            paused=value;
        }
        internal void Stop()
        {
            stream=null;
            if(active==0) return;
            if(Busy || paused) Check(waveOutReset(output));
            for(int i=0;i<Blocks;i++)
                if((active&(1<<i))!=0)
                {
                    Check(waveOutUnprepareHeader(output,IntPtr.Add(header,i*Size),Size));
                    active&=~(1<<i);
                }
            paused=false;
        }
        public void Dispose()
        {
            Stop();
            if(output!=IntPtr.Zero) Check(waveOutClose(output));
            Marshal.FreeHGlobal(header);
            Marshal.FreeHGlobal(data);
            output=header=data=IntPtr.Zero;
        }
    }
}
