using Spectra;
using System.Text;
using System.Text.Json;
var checks=0;
void Assert(bool x,string name){if(!x)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
void Throws(Action fn,string name){try{fn();}catch(InvalidOperationException){checks++;Console.WriteLine("PASS "+name);return;}throw new Exception("Expected failure: "+name);}
var root=Path.Combine(Path.GetTempPath(),"spectra-tests");
Throws(()=>Store.SafePath(root,"../escape"),"Reject parent traversal");
Throws(()=>Store.SafePath(root,Path.GetFullPath(Path.Combine(root,"..","outside"))),"Reject absolute paths outside instance");
Assert(Store.SafePath(root,"mods/a.jar").StartsWith(root),"Allow child paths");
Throws(()=>Store.Validate(new(){MinRam=4096,MaxRam=2048}),"Reject inverted RAM");
Throws(()=>Store.Validate(new(){MinRam=128}),"Reject tiny RAM");
Throws(()=>Store.Validate(new(){Width=100}),"Reject invalid dimensions");
var original=new Instance{Name="Тест",Version="1.20.1",Settings=new(){JavaPath=@"C:\Java\bin\javaw.exe",MaxRam=6144}};
var copy=JsonSerializer.Deserialize<Instance>(JsonSerializer.Serialize(original,Store.Json),Store.Json)!;
Assert(copy.Name==original.Name&&copy.Settings.MaxRam==6144&&copy.Id==original.Id,"Roundtrip persisted instance");
var defaults=new GameSettings{MaxRam=4096};var clone=defaults with{};clone.MaxRam=8192;Assert(defaults.MaxRam==4096,"New instance settings are isolated");
var nbtFile=Path.GetTempFileName();
try {
 using(var file=File.Create(nbtFile))using(var w=new BinaryWriter(file,Encoding.UTF8)) {
  void Str(string s){var b=Encoding.UTF8.GetBytes(s);w.Write((byte)(b.Length>>8));w.Write((byte)b.Length);w.Write(b);}
  w.Write((byte)10);Str("");w.Write((byte)9);Str("servers");w.Write((byte)10);w.Write(new byte[]{0,0,0,1});w.Write((byte)8);Str("name");Str("Тест сервер");w.Write((byte)8);Str("ip");Str("localhost:25565");w.Write((byte)0);w.Write((byte)0);
 }
 var json=JsonSerializer.Serialize(Nbt.Servers(nbtFile));Assert(json.Contains("localhost:25565"),"Read Java NBT server list");
 var rootData=Nbt.Load(nbtFile)!;var servers=(List<object>)rootData["servers"];((Dictionary<string,object>)servers[0])["name"]="Updated server";rootData["emptyLongs"]=new Nbt.NbtList(4);rootData["longs"]=new long[]{-1,1234567890123};Nbt.Save(nbtFile,rootData,true);
 var reloaded=Nbt.Load(nbtFile)!;Assert(((Dictionary<string,object>)((List<object>)reloaded["servers"])[0])["name"].ToString()=="Updated server","Write compressed NBT server changes");Assert(((Nbt.NbtList)reloaded["emptyLongs"]).ElementType==4,"Preserve empty list NBT type");Assert(((long[])reloaded["longs"])[1]==1234567890123,"Preserve long array NBT values");
}finally{File.Delete(nbtFile);File.Delete(nbtFile+".spectra-backup");}
Assert(UpdateService.ParseVersion("v0.4.2")==new Version(0,4,2,0),"Update tag normalization");
Assert(UpdateService.ParseVersion("0.4.10")>UpdateService.ParseVersion("0.4.2"),"Numeric update ordering");
Assert(UpdateService.ParseVersion("v0.5.0-beta")==null,"Prerelease tag excluded");
Assert(SecurityGuard.IsDangerousExecutable("mods/payload.exe"),"Block .exe in archive");
Assert(SecurityGuard.IsDangerousExecutable("config/run.ps1"),"Block .ps1 in archive");
Assert(SecurityGuard.IsDangerousExecutable("mods/CON.txt"),"Block Windows device names");
Assert(!SecurityGuard.IsDangerousExecutable("mods/sodium.jar"),"Allow .jar mod");
Assert(!SecurityGuard.IsPublicIp(System.Net.IPAddress.Parse("127.0.0.1")),"Reject loopback IPv4");
Assert(!SecurityGuard.IsPublicIp(System.Net.IPAddress.Parse("192.168.1.1")),"Reject LAN IPv4");
Assert(!SecurityGuard.IsPublicIp(System.Net.IPAddress.Parse("169.254.169.254")),"Reject link-local metadata IP");
Assert(!SecurityGuard.IsPublicIp(System.Net.IPAddress.Parse("::ffff:127.0.0.1")),"Reject IPv4-mapped loopback");
Assert(!SecurityGuard.IsPublicIp(System.Net.IPAddress.Parse("fc00::1")),"Reject IPv6 ULA");
Assert(SecurityGuard.IsPublicIp(System.Net.IPAddress.Parse("1.1.1.1")),"Allow public IPv4");
Assert(SecurityGuard.IsAllowedDataAssetPath("/instances/abc/icon.png"),"Allow instance icon on data.spectra.local");
Assert(SecurityGuard.IsAllowedDataAssetPath("/cache/content-icons/abc123.png"),"Allow mod icon cache PNG on data.spectra.local");
Assert(!SecurityGuard.IsAllowedDataAssetPath("/cache/content-icons/abc123.exe"),"Block non-PNG in icon cache on data.spectra.local");
Assert(!SecurityGuard.IsAllowedDataAssetPath("/config.json"),"Block config.json on data.spectra.local");
Assert(SecurityGuard.IsStrictServerAddress("play.hypixel.net:25565"),"Allow valid Minecraft server address");
Assert(!SecurityGuard.IsStrictServerAddress("evil.com --extra-arg"),"Block spaces in server address");
Assert(!SecurityGuard.IsAllowedDataAssetPath("/connections.dat"),"Block connections.dat on data.spectra.local");
Assert(!SecurityGuard.IsAllowedDataAssetPath("/instances/abc/../../config.json"),"Block traversal on data.spectra.local");
var cleanedCss=SecurityGuard.SanitizeThemeCss("@import url('https://evil.test/a.css'); body{background:url(https://evil.test/x.png);color:#fff}");
Assert(!cleanedCss.Contains("https://evil.test")&&!cleanedCss.Contains("@import")&&cleanedCss.Contains("color:#fff"),"Strip external URLs and @import from theme CSS");
Console.WriteLine($"{checks} core checks passed");
