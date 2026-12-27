using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Spectra;

public static class ChatMedia
{
 static readonly HttpClient Http=SecurityGuard.CreateSafePublicHttpClient(TimeSpan.FromSeconds(7));
 static readonly ConcurrentDictionary<string,object?> EmbedCache=new(StringComparer.OrdinalIgnoreCase);

 static ChatMedia()
 {
  Http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
  Http.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/json;q=0.9,*/*;q=0.8");
  Http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ru-RU,ru;q=0.9,en-US;q=0.8,en;q=0.7");
 }

 static Task<bool> IsSafePublicHost(Uri uri)=>SecurityGuard.IsSafePublicUriAsync(uri);

 static async Task<(HttpResponseMessage? Response,Uri FinalUri)> SafeGetAsync(Uri initial,int maxRedirects=3)
 {
  var current=initial;
  for(var hop=0;hop<=maxRedirects;hop++)
  {
   if(!await IsSafePublicHost(current).ConfigureAwait(false))return (null,current);
   using var req=new HttpRequestMessage(HttpMethod.Get,current);
   var resp=await Http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
   var code=(int)resp.StatusCode;
   if(code is 301 or 302 or 303 or 307 or 308 && resp.Headers.Location!=null)
   {
    var next=resp.Headers.Location.IsAbsoluteUri?resp.Headers.Location:new Uri(current,resp.Headers.Location);
    resp.Dispose();
    if(next.Scheme!="https")return (null,current);
    current=next;
    continue;
   }
   return (resp,current);
  }
  return (null,current);
 }

 public static async Task<object> SearchGifs(string query,string klipyKey)
 {
  query=(query??"").Trim();
  klipyKey=(klipyKey??"").Trim();
  var items=new List<object>();
  var provider="klipy";

  if(!string.IsNullOrWhiteSpace(klipyKey))
  {
   try
   {
    var endpoint=string.IsNullOrWhiteSpace(query)
     ?$"https://api.klipy.com/api/v1/{Uri.EscapeDataString(klipyKey)}/gifs/trending?page=1&per_page=24&customer_id=spectra"
     :$"https://api.klipy.com/api/v1/{Uri.EscapeDataString(klipyKey)}/gifs/search?page=1&per_page=24&q={Uri.EscapeDataString(query)}&customer_id=spectra";
    using var res=await Http.GetAsync(endpoint);
    if(res.IsSuccessStatusCode)
    {
     var node=JsonNode.Parse(await res.Content.ReadAsStringAsync());
     var arr=node?["data"]?["data"]?.AsArray()??node?["data"]?.AsArray();
     if(arr!=null)
     {
      foreach(var g in arr)
      {
       var file=g?["file"];
       var full=file?["hd"]?["gif"]?["url"]?.ToString()??file?["md"]?["gif"]?["url"]?.ToString()??file?["sm"]?["gif"]?["url"]?.ToString()??"";
       var preview=file?["sm"]?["gif"]?["url"]?.ToString()??file?["xs"]?["gif"]?["url"]?.ToString()??full;
       if(Uri.TryCreate(full,UriKind.Absolute,out var u)&&u.Scheme=="https")
        items.Add(new{id=g?["id"]?.ToString()??"",title=g?["title"]?.ToString()??"GIF",preview=preview,url=full});
      }
     }
     return new{provider,items};
    }
   }
   catch{}
  }

  // Public GIF search returning real, unique, query-matched .gif results (no API key required)
  try
  {
   provider="klipy";
   var slug=Regex.Replace(query.ToLowerInvariant(),@"[^\p{L}\p{N}]+","-").Trim('-');
   var pageUrl=string.IsNullOrWhiteSpace(slug)
    ?"https://tenor.com/"
    :"https://tenor.com/search/"+Uri.EscapeDataString(slug)+"-gifs";
   var (res,_)=await SafeGetAsync(new Uri(pageUrl));
   using(res)
   if(res!=null&&res.IsSuccessStatusCode)
   {
    var html=await res.Content.ReadAsStringAsync();
    var seenKeys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(Match m in Regex.Matches(html,@"https://media\.tenor\.com/([A-Za-z0-9_-]+)/([^""'\s<>\\]+\.gif)",RegexOptions.IgnoreCase))
    {
     var mediaKey=m.Groups[2].Value;
     var u=m.Value.Replace("\\/","/");
     if(!seenKeys.Add(mediaKey))continue;
     var title=Path.GetFileNameWithoutExtension(mediaKey).Replace('-',' ');
     items.Add(new{id=seenKeys.Count.ToString(),title=string.IsNullOrWhiteSpace(title)?"GIF":title,preview=u,url=u});
     if(items.Count>=36)break;
    }
   }
  }
  catch{}

  return new{provider,items};
 }

 static string? ExtractYouTubeId(Uri uri)
 {
  var host=uri.Host.ToLowerInvariant();
  if(host is "youtu.be" or "www.youtu.be")
  {
   var seg=uri.AbsolutePath.Trim('/').Split('/')[0];
   return Regex.IsMatch(seg,@"^[A-Za-z0-9_-]{11}$")?seg:null;
  }
  if(host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
  {
   var m=Regex.Match(uri.Query,@"[?&]v=([A-Za-z0-9_-]{11})");
   if(m.Success)return m.Groups[1].Value;
   var s=Regex.Match(uri.AbsolutePath,@"^/(?:shorts|embed|live)/([A-Za-z0-9_-]{11})");
   if(s.Success)return s.Groups[1].Value;
  }
  return null;
 }

 static string Meta(string html,params string[] keys)
 {
  foreach(var key in keys)
  {
   var m=Regex.Match(html,$@"<meta\s+[^>]*(?:property|name)=[""']{Regex.Escape(key)}[""'][^>]*content=[""']([^""']+)[""']",RegexOptions.IgnoreCase);
   if(!m.Success)m=Regex.Match(html,$@"<meta\s+[^>]*content=[""']([^""']+)[""'][^>]*(?:property|name)=[""']{Regex.Escape(key)}[""']",RegexOptions.IgnoreCase);
   if(m.Success)return WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
  }
  return "";
 }

 public static async Task<object?> FetchEmbed(string url)
 {
  if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||!await IsSafePublicHost(uri))return null;
  var key=uri.AbsoluteUri;
  if(EmbedCache.TryGetValue(key,out var cached))return cached;
  if(EmbedCache.Count>200)EmbedCache.Clear();

  try
  {
   var ytId=ExtractYouTubeId(uri);
   if(ytId!=null)
   {
    var oembedUrl="https://www.youtube.com/oembed?format=json&url="+Uri.EscapeDataString("https://www.youtube.com/watch?v="+ytId);
    using var res=await Http.GetAsync(oembedUrl);
    if(res.IsSuccessStatusCode)
    {
     var n=JsonNode.Parse(await res.Content.ReadAsStringAsync());
     var result=new
     {
      kind="youtube",
      site="YouTube",
      title=n?["title"]?.ToString()??"YouTube Video",
      author=n?["author_name"]?.ToString()??"",
      description="",
      image=n?["thumbnail_url"]?.ToString()??$"https://i.ytimg.com/vi/{ytId}/hqdefault.jpg",
      url=key,
      videoId=ytId,
      color="#ff2d2d"
     };
     EmbedCache[key]=result;
     return result;
    }
   }

   var (resp,finalUri)=await SafeGetAsync(uri);
   if(resp==null)return null;
   using var ownedResp=resp;
   if(!ownedResp.IsSuccessStatusCode)return null;
   uri=finalUri;
   var ct=ownedResp.Content.Headers.ContentType?.MediaType??"";
   if(!ct.Contains("html",StringComparison.OrdinalIgnoreCase))return null;
   await using var stream=await ownedResp.Content.ReadAsStreamAsync();
   var buf=new byte[131072];
   var total=0;
   while(total<buf.Length)
   {
    var read=await stream.ReadAsync(buf.AsMemory(total,buf.Length-total));
    if(read==0)break;
    total+=read;
   }
   var html=System.Text.Encoding.UTF8.GetString(buf,0,total);
   var ogTitle=Meta(html,"og:title","twitter:title");
   var ogDesc=Meta(html,"og:description","twitter:description","description");
   var ogImage=Meta(html,"og:image","twitter:image");
   var ogSite=Meta(html,"og:site_name");
   var color=Meta(html,"theme-color");
   if(string.IsNullOrWhiteSpace(ogTitle)&&string.IsNullOrWhiteSpace(ogDesc)&&string.IsNullOrWhiteSpace(ogImage))
   {
    EmbedCache[key]=null;
    return null;
   }
   if(string.IsNullOrWhiteSpace(ogTitle))
   {
    var tm=Regex.Match(html,@"<title[^>]*>([^<]+)</title>",RegexOptions.IgnoreCase);
    if(tm.Success)ogTitle=WebUtility.HtmlDecode(tm.Groups[1].Value).Trim();
   }
   if(!string.IsNullOrWhiteSpace(ogImage)&&!ogImage.StartsWith("https://",StringComparison.OrdinalIgnoreCase))
   {
    if(Uri.TryCreate(uri,ogImage,out var resolved)&&resolved.Scheme=="https")ogImage=resolved.AbsoluteUri;
    else ogImage="";
   }
   var hostLower=uri.Host.ToLowerInvariant();
   var isGifSite=hostLower.Contains("klipy.com")||hostLower.Contains("tenor.com")||hostLower.Contains("giphy.com");
   if(isGifSite)
   {
    var gifUrl=ogImage;
    if(hostLower.Contains("klipy.com"))
    {
     var km=Regex.Match(html,@"https://static\.klipy\.com/ii/[^""'\s<>\\]+\.(?:gif|webp)",RegexOptions.IgnoreCase);
     if(km.Success)gifUrl=km.Value.Replace("\\/","/");
    }
    else if(hostLower.Contains("tenor.com"))
    {
     var tm=Regex.Match(html,@"https://media\.tenor\.com/[A-Za-z0-9_-]+/[^""'\s<>\\]+\.gif",RegexOptions.IgnoreCase);
     if(tm.Success)gifUrl=tm.Value.Replace("\\/","/");
    }
    if(!string.IsNullOrWhiteSpace(gifUrl))
    {
     var gifEmbed=new{kind="gif",site=string.IsNullOrWhiteSpace(ogSite)?uri.Host:ogSite,title=ogTitle,author="",description="",image=gifUrl,url=key,videoId="",color=""};
     EmbedCache[key]=gifEmbed;
     return gifEmbed;
    }
   }
   var embed=new
   {
    kind="link",
    site=string.IsNullOrWhiteSpace(ogSite)?uri.Host:ogSite,
    title=ogTitle.Length>140?ogTitle[..140]+"…":ogTitle,
    author="",
    description=ogDesc.Length>240?ogDesc[..240]+"…":ogDesc,
    image=ogImage,
    url=key,
    videoId="",
    color=Regex.IsMatch(color,@"^#[0-9a-fA-F]{3,8}$")?color:""
   };
   EmbedCache[key]=embed;
   return embed;
  }
  catch
  {
   return null;
  }
 }
}
