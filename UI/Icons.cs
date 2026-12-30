using System.Security.Cryptography;
using System.Text;
using GameHelper;
using SkiaSharp;

namespace Poe2Market;

public sealed class IconCache
{
    private static readonly HttpClient Client=new() {Timeout=TimeSpan.FromSeconds(8)};
    private readonly string dir;
    private readonly HashSet<string> inFlight=new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> failed=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,(nint Handle,uint Width,uint Height)> loaded=new(StringComparer.OrdinalIgnoreCase);
    private readonly object gate=new();

    static IconCache() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("Poe2Market/1.6");

    public IconCache(string pluginDir)
    {
        dir=Path.Combine(pluginDir,"cache","icons");
    }

    public bool TryGet(string url,out nint handle,out uint width,out uint height)
    {
        handle=0;width=0;height=0;
        if(string.IsNullOrWhiteSpace(url) || !IsAllowedUrl(url))return false;

        lock(gate)
        {
            if(loaded.TryGetValue(url,out var entry))
            {
                handle=entry.Handle;width=entry.Width;height=entry.Height;
                return handle!=0;
            }
            if(failed.Contains(url) || inFlight.Contains(url))return false;
        }

        string file=CachePath(url);
        if(File.Exists(file))
        {
            try
            {
                Core.Overlay.AddOrGetImagePointer(file,srgb:false,out nint ptr,out uint w,out uint h);
                if(ptr!=0 && w>0 && h>0)
                {
                    lock(gate)loaded[url]=(ptr,w,h);
                    handle=ptr;width=w;height=h;
                    return true;
                }
            }
            catch(Exception)
            {
                lock(gate)failed.Add(url);
                return false;
            }
        }

        bool start=false;
        lock(gate)
        {
            if(inFlight.Count<6 && inFlight.Add(url))start=true;
        }
        if(start) _ = Task.Run(()=>DownloadAsync(url,file));
        return false;
    }

    private static bool IsAllowedUrl(string url)
    {
        string clean=url.Split('?')[0];
        bool okHost=url.StartsWith("https://web.poecdn.com/",StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://assets.poe.ninja/",StringComparison.OrdinalIgnoreCase);
        bool okExt=clean.EndsWith(".png",StringComparison.OrdinalIgnoreCase)
            || clean.EndsWith(".webp",StringComparison.OrdinalIgnoreCase);
        return okHost && okExt;
    }

    private string CachePath(string url)
    {
        string hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))).ToLowerInvariant()[..24];
        return Path.Combine(dir,hash+".png");
    }

    private async Task DownloadAsync(string url,string file)
    {
        try
        {
            Directory.CreateDirectory(dir);
            using var res=await Client.GetAsync(url).ConfigureAwait(false);
            if(!res.IsSuccessStatusCode)
            {
                lock(gate)failed.Add(url);
                return;
            }
            byte[] bytes=await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            if(bytes.Length<64 || bytes.Length>2_000_000)
            {
                lock(gate)failed.Add(url);
                return;
            }
            // Convert WebP (from poe.ninja Currency/Gems) to PNG via SkiaSharp so Overlay loads it cleanly.
            if(url.Split('?')[0].EndsWith(".webp",StringComparison.OrdinalIgnoreCase))
            {
                using var bmp=SKBitmap.Decode(bytes);
                if(bmp==null){lock(gate)failed.Add(url);return;}
                using var img=SKImage.FromBitmap(bmp);
                using var data=img.Encode(SKEncodedImageFormat.Png,100);
                bytes=data.ToArray();
            }
            string tmp=file+".tmp";
            await File.WriteAllBytesAsync(tmp,bytes).ConfigureAwait(false);
            File.Move(tmp,file,true);
        }
        catch(Exception)
        {
            lock(gate)failed.Add(url);
        }
        finally
        {
            lock(gate)inFlight.Remove(url);
        }
    }
}
