// SPDX-License-Identifier: MPL-2.0
using System;

namespace Doomfist
{
    // The two sounds share a single output clock. A long tail can outlive the
    // base hit, and a one-shot charge never restarts with the base loop.
    internal struct SkillTrack
    {
        readonly short[] source,layer;
        readonly bool loop;
        readonly double step;
        int cursor;
        double position;
        float previousGain;

        internal SkillTrack(short[] source,float gain,bool loop,short[] layer=null,
            float rate=1,float elapsed=0)
        {
            this.source=source;
            this.layer=layer;
            this.loop=loop;
            previousGain=gain;
            cursor=0;
            step=rate;
            position=elapsed*48000;
        }

        internal int Fill(short[] buffer,float gain)
        {
            if(source==null) return 0;
            int count=buffer.Length;
            if(!loop)
            {
                int left=source.Length-cursor;
                if(layer!=null && position<layer.Length)
                    left=Math.Max(left,(int)Math.Ceiling((layer.Length-position)/step));
                count=Math.Min(count,left);
            }
            if(count<=0) return 0;
            float slope=(gain-previousGain)/count;
            for(int j=0;j<count;j++)
            {
                float value=cursor<source.Length ? source[cursor++] : 0;
                if(loop && cursor==source.Length) cursor=0;
                if(layer!=null && position<layer.Length)
                {
                    int i=(int)position;
                    float a=layer[i], b=i+1<layer.Length ? layer[i+1] : 0;
                    value+=a+(b-a)*(float)(position-i);
                    position+=step;
                }
                value*=previousGain+slope*(j+1);
                // Leave low levels alone and round off coincident transients.
                if(layer!=null && Math.Abs(value)>27000)
                {
                    float over=Math.Abs(value)-27000;
                    value=Math.Sign(value)*(27000+over/(1+over/5700));
                }
                buffer[j]=(short)Math.Max(short.MinValue,Math.Min(short.MaxValue,value));
            }
            previousGain=gain;
            return count;
        }
    }
}
