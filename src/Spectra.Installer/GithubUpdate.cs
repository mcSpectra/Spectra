using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
namespace Spectra.Installer;
public sealed class UpdatePackage(string folder,string package,string version):IDisposable
{public string File=>package;public string Version=>version;public void Dispose()=>GithubUpdate.Cleanup(folder);}
public sealed record GithubReleaseInfo(string Version,string Source,string? AssetUrl,string? AssetName,string? CommitSha,string? CommitMessage);
public static class GithubUpdate
{
 const string Api="https://api.github.com/repos/MineShprot1/Spectra";
 static readonly HttpClient Http=new(){Timeout=TimeSpan.FromMinutes(30)};
 static GithubUpdate(){Http.DefaultRequestHeaders.UserAgent.ParseAdd("SpectraSetup/0.31.1");}
 public static void Cleanup(string folder){var full=Path.GetFullPath(folder);var allowed=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"SpectraUpdate"))+Path.DirectorySeparatorChar;if(!full.StartsWith(allowed,StringComparison.OrdinalIgnoreCase))return;try{Directory.Delete(full,true);}catch{}}
 static async Task<JsonNode> Json(string url,CancellationToken ct){using var request=new HttpRequestMessage(HttpMethod.Get,url);request.Headers.CacheControl=new(){NoCache=true};using var response=await Http.SendAsync(request,ct);response.EnsureSuccessStatusCode();var text=await response.Content.ReadAsStringAsync(ct);if(text.Length>16*1024*1024)throw new IOException("Response too large.");return JsonNode.Parse(text)??throw new IOException("Empty response.");}
 static async Task Download(string url,string file,CancellationToken ct,long limit,Action<long,long>? onProgress=null){using var response=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);response.EnsureSuccessStatusCode();var total=response.Content.Headers.ContentLength??0;if(total>limit)throw new IOException("Download too large.");await using var input=await response.Content.ReadAsStreamAsync(ct);await using var output=System.IO.File.Create(file);var buffer=new byte[131072];int count;long read=0,last=0;while((count=await input.ReadAsync(buffer,ct))>0){read+=count;if(read>limit)throw new IOException("Download too large.");await output.WriteAsync(buffer.AsMemory(0,count),ct);if(onProgress!=null){var now=Environment.TickCount64;if(now-last>=120||read==total){last=now;onProgress(read,total);}}}}
 static string Sha(string value){if(!Regex.IsMatch(value,@"\A[a-f0-9]{40}\z"))throw new IOException("Invalid commit.");return value;}
 static string GitHash(string file){using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);using var stream=System.IO.File.OpenRead(file);hash.AppendData(Encoding.UTF8.GetBytes("blob "+stream.Length+"\0"));var b=new byte[131072];int n;while((n=stream.Read(b))>0)hash.AppendData(b.AsSpan(0,n));return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();}
 public static bool IsNewerVersion(string candidate,string current)
 {
  static int[] Parts(string v)=>Regex.Matches(v,@"\d+").Select(m=>int.TryParse(m.Value,out var n)?n:0).ToArray();
  var a=Parts(candidate);var b=Parts(current);
  for(var i=0;i<Math.Max(a.Length,b.Length);i++){var x=i<a.Length?a[i]:0;var y=i<b.Length?b[i]:0;if(x!=y)return x>y;}
  return false;
 }
 static string CleanTagVersion(string? raw){var m=Regex.Match(raw??"",@"\d+\.\d+\.\d+");return m.Success?m.Value:"";}
 public static async Task<GithubReleaseInfo?> CheckLatestAsync(CancellationToken ct)
 {
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
  timeout.CancelAfter(TimeSpan.FromSeconds(10));
  string? releaseVersion=null,assetUrl=null,assetName=null;
  try{
   var rel=await Json(Api+"/releases/latest",timeout.Token);
   var tag=CleanTagVersion(rel["tag_name"]?.ToString()??rel["name"]?.ToString());
   if(tag.Length>0){
    releaseVersion=tag;
    var assets=rel["assets"]?.AsArray();
    if(assets!=null){
     foreach(var a in assets){
      var name=a?["name"]?.ToString()??"";
      var url=a?["browser_download_url"]?.ToString()??"";
      if(name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)&&!name.Contains("setup",StringComparison.OrdinalIgnoreCase)&&!name.Contains("installer",StringComparison.OrdinalIgnoreCase)&&Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.Scheme=="https"){
       assetUrl=url;assetName=name;break;
      }
     }
    }
   }
  }catch{}
  string? mainVersion=null,mainSha=null,mainMsg=null;
  try{
   var head=await Json(Api+"/commits/main",timeout.Token);
   mainSha=Sha(head["sha"]!.ToString());
   mainMsg=head["commit"]?["message"]?.ToString().Split('\n')[0].Trim();
   var manifest=await Json(Api+"/contents/launcher-channel.json?ref="+mainSha,timeout.Token);
   var release=JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(manifest["content"]!.ToString().Replace("\n",""))));
   var ver=release?["version"]?.ToString()??"";
   if(release?["channel"]?.ToString()=="stable"&&Regex.IsMatch(ver,@"\A\d+\.\d+\.\d+\z"))mainVersion=ver;
  }catch{}
  if(releaseVersion!=null&&(mainVersion==null||!IsNewerVersion(mainVersion,releaseVersion)))
   return new(releaseVersion,assetUrl!=null?"GitHub Release":"GitHub",assetUrl,assetName,mainSha,mainMsg);
  if(mainVersion!=null)
   return new(mainVersion,"GitHub · main",null,null,mainSha,mainMsg);
  return null;
 }
 public static async Task<UpdatePackage> Prepare(string installed,IProgress<SetupProgress> progress,CancellationToken ct,GithubReleaseInfo? known=null)
 {
  var job=Path.Combine(Path.GetTempPath(),"SpectraUpdate",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(job);
  try{
   var info=known??await CheckLatestAsync(ct);
   if(info?.AssetUrl is {Length:>0} url){
    var zipPath=Path.Combine(job,"release.zip");
    var label="GitHub Release · v"+info.Version+(info.AssetName!=null?" ("+info.AssetName+")":"");
    progress.Report(new("download",label,0,0));
    await Download(url,zipPath,ct,512L*1024*1024,(done,total)=>{
     var detail=total>0?$"{label} · {done/1048576.0:F1} / {total/1048576.0:F1} MB":$"{label} · {done/1048576.0:F1} MB";
     progress.Report(new("download",detail,done,total));
    });
    using(var probe=ZipFile.OpenRead(zipPath)){
     if(probe.GetEntry("Spectra.exe")!=null)return new(job,zipPath,info.Version);
     var nested=probe.Entries.FirstOrDefault(e=>e.FullName.EndsWith("/Spectra.exe",StringComparison.OrdinalIgnoreCase));
     if(nested!=null){
      var prefix=nested.FullName[..^"Spectra.exe".Length];
      var flat=Path.Combine(job,"flat");Directory.CreateDirectory(flat);
      foreach(var entry in probe.Entries){
       ct.ThrowIfCancellationRequested();
       if(!entry.FullName.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||entry.FullName.EndsWith('/'))continue;
       var relPath=entry.FullName[prefix.Length..];if(relPath.Length==0)continue;
       var dest=InstallEngine.Under(flat,relPath);Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
       entry.ExtractToFile(dest,true);
      }
      var repacked=Path.Combine(job,"latest.zip");
      ZipFile.CreateFromDirectory(flat,repacked,CompressionLevel.Fastest,false);
      return new(job,repacked,info.Version);
     }
    }
   }
   progress.Report(new("download","GitHub · main",0,0));var head=await Json(Api+"/commits/main",ct);var sha=Sha(head["sha"]!.ToString());var treeSha=Sha(head["commit"]!["tree"]!["sha"]!.ToString());
   var manifest=await Json(Api+"/contents/launcher-channel.json?ref="+sha,ct);var release=JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(manifest["content"]!.ToString().Replace("\n",""))))!;var version=release["version"]?.ToString()??"";
   if(release["channel"]?.ToString()!="stable"||!Regex.IsMatch(version,@"\A\d+\.\d+\.\d+\z"))throw new IOException("GitHub does not point to a stable release.");
   var tree=await Json(Api+"/git/trees/"+treeSha+"?recursive=1",ct);if(tree["truncated"]?.GetValue<bool>()==true)throw new IOException("Incomplete source tree.");
   var source=Path.Combine(job,"source");Directory.CreateDirectory(source);var files=tree["tree"]!.AsArray().Where(f=>f?["type"]?.ToString()=="blob"&&(f["path"]!.ToString().StartsWith("src/Spectra/",StringComparison.Ordinal)||new[]{"Directory.Build.props","Directory.Build.targets","NuGet.Config","global.json","launcher-channel.json"}.Contains(f["path"]!.ToString()))).ToArray();
   if(files.Length>10000||files.Sum(f=>f!["size"]!.GetValue<long>())>256L*1024*1024)throw new IOException("Source too large.");long completed=0;
   await Parallel.ForEachAsync(files,new ParallelOptions{MaxDegreeOfParallelism=6,CancellationToken=ct},async(f,token)=>{var path=f!["path"]!.ToString();if(path.Split('/').Any(p=>p is "bin" or "obj" or ".git" or "node_modules"))return;if(f["mode"]?.ToString() is not ("100644" or "100755"))throw new IOException("Unsupported source entry.");var size=f["size"]!.GetValue<long>();if(size<0||size>32*1024*1024)throw new IOException("Source file too large.");var dest=InstallEngine.Under(source,path);Directory.CreateDirectory(Path.GetDirectoryName(dest)!);var expected=Sha(f["sha"]!.ToString());var reuse=path.StartsWith("src/Spectra/",StringComparison.Ordinal)?InstallEngine.Under(installed,path["src/Spectra/".Length..]):"";
    if(System.IO.File.Exists(reuse)&&new FileInfo(reuse).Length==size&&GitHash(reuse)==expected)System.IO.File.Copy(reuse,dest);else await Download("https://raw.githubusercontent.com/MineShprot1/Spectra/"+sha+"/"+path,dest,token,32*1024*1024);
    if(GitHash(dest)!=expected)throw new IOException("Source checksum mismatch.");var n=Interlocked.Increment(ref completed);if(n%8==0||n==files.Length)progress.Report(new("download","GitHub · "+n+" / "+files.Length,n,files.Length));});
   var dotnet=await Sdk(job,progress,ct);var publish=Path.Combine(job,"publish");progress.Report(new("prepare",".NET · "+version,0,0));
   System.IO.File.WriteAllText(Path.Combine(source,"src/Spectra/build-commit.txt"),sha);System.IO.File.WriteAllText(Path.Combine(source,"src/Spectra/build-commit-name.txt"),head["commit"]!["message"]!.ToString().Split('\n')[0]);
   var buildInfo=new ProcessStartInfo(dotnet){WorkingDirectory=source,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var arg in new[]{"publish","src/Spectra/Spectra.csproj","-c","Release","-r","win-x64","--self-contained","true","-p:SpectraChannel=stable","-o",publish})buildInfo.ArgumentList.Add(arg);buildInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"]="1";
   using var process=Process.Start(buildInfo)??throw new IOException("Cannot start .NET SDK.");var stdout=process.StandardOutput.ReadToEndAsync(ct);var stderr=process.StandardError.ReadToEndAsync(ct);try{await process.WaitForExitAsync(ct);}catch{try{process.Kill(true);}catch{}throw;}var log=await stdout+"\n"+await stderr;System.IO.File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SpectraSetup-build.log"),log);if(process.ExitCode!=0)throw new IOException("Build failed. Details: %LOCALAPPDATA%/SpectraSetup-build.log");
   var package=Path.Combine(job,"latest.zip");ZipFile.CreateFromDirectory(publish,package,CompressionLevel.Fastest,false);return new(job,package,version);
  }catch{Cleanup(job);throw;}
 }
 static async Task<string> Sdk(string job,IProgress<SetupProgress> progress,CancellationToken ct)
 {
  var system=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet","dotnet.exe");
  if(System.IO.File.Exists(system))try{using var probe=Process.Start(new ProcessStartInfo(system,"--list-sdks"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true});if(probe!=null){var list=await probe.StandardOutput.ReadToEndAsync(ct);await probe.WaitForExitAsync(ct);if(list.Split('\n').Any(line=>line.StartsWith("8.")))return system;}}catch(System.ComponentModel.Win32Exception){}
  var metadata=await Json("https://builds.dotnet.microsoft.com/dotnet/release-metadata/8.0/releases.json",ct);var latest=metadata["latest-sdk"]!.ToString();if(!Regex.IsMatch(latest,@"\A8\.\d+\.\d+\z"))throw new IOException("Invalid SDK version.");var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SpectraSetup","sdk",latest);var exe=Path.Combine(root,"dotnet.exe");var marker=Path.Combine(root,"verified.txt");if(System.IO.File.Exists(exe)&&System.IO.File.Exists(marker))return exe;
  var sdk=metadata["releases"]!.AsArray().SelectMany(r=>r?["sdks"]?.AsArray()??new JsonArray()).First(r=>r?["version"]?.ToString()==latest)!;
  var asset=sdk["files"]!.AsArray().First(f=>f?["rid"]?.ToString()=="win-x64"&&f["name"]!.ToString().EndsWith(".zip"))!;var url=new Uri(asset["url"]!.ToString());if(url.Scheme!="https"||url.Host is not ("builds.dotnet.microsoft.com" or "download.visualstudio.microsoft.com"))throw new IOException("Unexpected SDK host.");
  progress.Report(new("download","Microsoft .NET SDK 8 · "+latest,0,0));var archive=Path.Combine(job,"sdk.zip");await Download(url.AbsoluteUri,archive,ct,512L*1024*1024);await using(var file=System.IO.File.OpenRead(archive)){var hash=Convert.ToHexString(await SHA512.HashDataAsync(file,ct));if(!hash.Equals(asset["hash"]!.ToString(),StringComparison.OrdinalIgnoreCase))throw new IOException("SDK checksum mismatch.");}
  var staging=Path.Combine(job,"sdk");using(var zip=ZipFile.OpenRead(archive))foreach(var entry in zip.Entries){ct.ThrowIfCancellationRequested();var dest=InstallEngine.Under(staging,entry.FullName);if(entry.FullName.EndsWith('/')){Directory.CreateDirectory(dest);continue;}Directory.CreateDirectory(Path.GetDirectoryName(dest)!);entry.ExtractToFile(dest);}
  System.IO.File.WriteAllText(Path.Combine(staging,"verified.txt"),asset["hash"]!.ToString());Directory.CreateDirectory(root);foreach(var file in Directory.EnumerateFiles(staging,"*",SearchOption.AllDirectories)){ct.ThrowIfCancellationRequested();if(Path.GetFileName(file)=="verified.txt")continue;var dest=InstallEngine.Under(root,Path.GetRelativePath(staging,file));Directory.CreateDirectory(Path.GetDirectoryName(dest)!);System.IO.File.Copy(file,dest,true);}System.IO.File.WriteAllText(marker,asset["hash"]!.ToString());return exe;
 }
}
