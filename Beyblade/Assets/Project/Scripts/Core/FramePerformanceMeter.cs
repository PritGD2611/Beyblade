using System;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Bounded frame-time sample window for local match diagnostics.</summary>
    public sealed class FramePerformanceMeter
    {
        const int Capacity=8192;
        readonly float[] _samples=new float[Capacity],_sorted=new float[Capacity];
        int _count,_next;
        double _sum;
        public int Count=>_count;
        public double MeanMs=>_count==0?0:_sum/_count;
        public double MeanFps=>MeanMs>0?1000/MeanMs:0;
        public void Reset(){_count=0;_next=0;_sum=0;}
        public void Record(float seconds)
        {
            if(seconds<=0||float.IsNaN(seconds)||float.IsInfinity(seconds))return;
            float ms=seconds*1000;
            if(_count==Capacity)_sum-=_samples[_next];else _count++;
            _samples[_next]=ms;_sum+=ms;_next=(_next+1)%Capacity;
        }
        public float Percentile(float percentile)
        {
            if(_count==0)return 0;
            Array.Copy(_samples,_sorted,_count);
            Array.Sort(_sorted,0,_count);
            return _sorted[Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(percentile)*_count)-1,0,_count-1)];
        }
        public string Summary=>$"{_count} frames | {MeanFps:F1} FPS | mean {MeanMs:F2} ms | p95 {Percentile(.95f):F2} ms";
    }
}
