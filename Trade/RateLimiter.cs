using System.Globalization;
using System.Net.Http.Headers;

namespace Poe2Market;

public sealed class TradeRateLimiter
{
    private sealed class Window
    {
        public int Max;
        public long LengthMs;
        public int Others;
        public long ReadAt;
        public long OthersUntil;
    }

    private const long LongWindowMs=3_600_000;
    private readonly object gate=new();
    private readonly List<Window> windows=new();
    private readonly Queue<long> sent=new();
    private long blockedUntil;

    public TradeRateLimiter(params (int Max,int Seconds)[] defaults)
    {
        foreach(var (max,seconds) in defaults)
            windows.Add(new Window {Max=max,LengthMs=seconds*1000L});
    }

    public int WaitSeconds(long nowMs=0)
    {
        if(nowMs<=0)nowMs=Environment.TickCount64;
        lock(gate)
        {
            return WaitSecondsLocked(nowMs);
        }
    }

    public bool TryReserveRequest(out int waitSeconds, out bool serverBlocked, long nowMs = 0)
    {
        if (nowMs <= 0) nowMs = Environment.TickCount64;
        lock (gate)
        {
            waitSeconds = WaitSecondsLocked(nowMs);
            serverBlocked = blockedUntil > nowMs;
            if (waitSeconds > 0) return false;

            sent.Enqueue(nowMs);
            long longest = windows.Count == 0 ? 0 : windows.Max(window => window.LengthMs);
            while (sent.Count > 0 && sent.Peek() + longest <= nowMs) sent.Dequeue();
            return true;
        }
    }

    private int WaitSecondsLocked(long nowMs)
    {
        long ready = ReadyAtLocked(nowMs);
        return ready <= nowMs ? 0 : (int)Math.Ceiling((ready - nowMs) / 1000.0);
    }

    public void Block(int seconds,long nowMs=0)
    {
        if(seconds<=0)return;
        if(nowMs<=0)nowMs=Environment.TickCount64;
        lock(gate)blockedUntil=Math.Max(blockedUntil,nowMs+seconds*1000L);
    }

    public void UpdateFromHeaders(HttpResponseHeaders headers,long nowMs=0)
    {
        if(nowMs<=0)nowMs=Environment.TickCount64;
        if(headers.RetryAfter?.Delta is { } delta && delta.TotalSeconds>0)
            Block((int)Math.Ceiling(delta.TotalSeconds),nowMs);

        if(!headers.TryGetValues("X-Rate-Limit-Rules",out var ruleValues))return;
        var rules=string.Join(",",ruleValues).Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        var updated=new List<Window>();
        lock(gate)
        {
            foreach(string rule in rules)
            {
                if(!headers.TryGetValues("X-Rate-Limit-"+rule,out var limVals) ||
                   !headers.TryGetValues("X-Rate-Limit-"+rule+"-State",out var stateVals))continue;
                var limits=ParseTriples(string.Join(",",limVals));
                var states=ParseTriples(string.Join(",",stateVals));
                foreach(var s in states)
                    if(s.C>0)blockedUntil=Math.Max(blockedUntil,nowMs+s.C*1000L);

                for(int i=0;i<limits.Count;i++)
                {
                    var lim=limits[i];
                    if(lim.A<=0 || lim.B<=0)continue;
                    var w=new Window {Max=lim.A,LengthMs=lim.B*1000L};
                    int match=states.FindIndex(s=>s.B==lim.B);
                    if(match>=0)
                    {
                        var st=states[match];
                        w.Others=Math.Max(0,st.A-OwnCountLocked(w,nowMs));
                        w.ReadAt=nowMs;
                        states[match]=(st.A,0,st.C);
                    }
                    updated.Add(w);
                }
            }
            if(updated.Count==0)return;
            foreach(var w in updated)
            {
                w.OthersUntil=nowMs+w.LengthMs;
                foreach(var shorter in updated)
                    if(shorter.LengthMs<w.LengthMs && shorter.Others==0 && shorter.ReadAt==nowMs)
                        w.OthersUntil=Math.Min(w.OthersUntil,nowMs+w.LengthMs-shorter.LengthMs);
            }
            windows.Clear();
            windows.AddRange(updated);
        }
    }

    private long ReadyAtLocked(long nowMs)
    {
        double longSpent=0;
        foreach(var w in windows)
            if(w.LengthMs>=LongWindowMs)
                longSpent=Math.Max(longSpent,(double)OwnCountLocked(w,nowMs)/Math.Max(1,w.Max/2));
        double share=0.65-0.35*Math.Clamp((longSpent-0.5)*2.0,0.0,1.0);

        long ready=Math.Max(nowMs,blockedUntil);
        foreach(var w in windows)
        {
            bool isLong=w.LengthMs>=LongWindowMs;
            int ownAllowed=isLong?Math.Max(1,w.Max/2):Math.Max(1,(int)Math.Floor(w.Max*share+1e-6));
            ready=Math.Max(ready,OwnBelowLocked(w,ownAllowed,nowMs));
            ready=Math.Max(ready,TotalBelowLocked(w,isLong,nowMs));
        }
        return ready;
    }

    private int OwnCountLocked(Window w,long nowMs)
    {
        int count=0;
        foreach(long ts in sent)if(ts+w.LengthMs>nowMs)count++;
        return count;
    }

    private long OwnBelowLocked(Window w,int allowed,long nowMs)
    {
        allowed=Math.Max(1,allowed);
        int active=OwnCountLocked(w,nowMs);
        if(active<allowed)return nowMs;
        int skip=sent.Count-allowed;
        int idx=0;
        foreach(long ts in sent)
        {
            if(idx==skip)return ts+w.LengthMs;
            idx++;
        }
        return nowMs;
    }

    private long TotalBelowLocked(Window w,bool isLong,long nowMs)
    {
        int cap=Math.Max(1,(int)Math.Floor(w.Max*0.85));
        int others=w.OthersUntil>nowMs?w.Others:0;
        int total=OwnCountLocked(w,nowMs)+others;
        if(total<cap)return nowMs;
        long again=w.OthersUntil;
        if(isLong)
        {
            long lastSent=sent.Count>0?sent.Last():w.ReadAt;
            long pauseMs=(total>=w.Max?30:total>=w.Max*95/100?15:5)*60_000L;
            again=Math.Max(w.ReadAt,lastSent)+pauseMs;
        }
        else if(others>0)
            again=Math.Max(again,OwnBelowLocked(w,cap,nowMs));
        if(others<cap)
        {
            long own=OwnBelowLocked(w,cap-others,nowMs);
            again=others>0 || isLong?Math.Min(again,own):own;
        }
        return Math.Max(nowMs,again);
    }

    private static List<(int A,int B,int C)> ParseTriples(string header)
    {
        var result=new List<(int,int,int)>();
        foreach(string part in header.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            var seg=part.Split(':');
            if(seg.Length==3 &&
               int.TryParse(seg[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out int a) &&
               int.TryParse(seg[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int b) &&
               int.TryParse(seg[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out int c))
                result.Add((a,b,c));
        }
        return result;
    }
}
