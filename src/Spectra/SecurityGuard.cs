using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Spectra;

public static class SecurityGuard
{
 static readonly HashSet<string> DangerousExtensions=new(StringComparer.OrdinalIgnoreCase)
 {
  ".exe",".dll",".sys",".drv",".scr",".com",".pif",".bat",".cmd",
  ".ps1",".psm1",".psd1",".vbs",".vbe",".js",".jse",".wsf",".wsh",
  ".hta",".msi",".msp",".mst",".lnk",".reg",".inf",".cpl",
  ".application",".gadget",".msc",".ocx",".ax",".jar.exe"
 };

 static readonly HashSet<string> AllowedDataImageExts=new(StringComparer.OrdinalIgnoreCase)
 {
  ".png",".jpg",".jpeg",".webp",".gif",".bmp",".ico"
 };

 public static bool IsDangerousExecutable(string path)
 {
  if(string.IsNullOrWhiteSpace(path))return false;
  var name=Path.GetFileName(path.Replace('\\','/').TrimEnd('/'));
  if(string.IsNullOrEmpty(name))return false;
  if(Regex.IsMatch(name,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)",RegexOptions.IgnoreCase))return true;
  var ext=Path.GetExtension(name);
  return !string.IsNullOrEmpty(ext)&&DangerousExtensions.Contains(ext);
 }

 public static bool IsSymlink(ZipArchiveEntry entry)=>((entry.ExternalAttributes>>16)&0xF000)==0xA000;

 public static async Task<long> ExtractEntrySafeAsync(ZipArchiveEntry entry,string destPath,long currentTotal,long maxTotalBytes,long maxFileBytes=512L*1024*1024,bool blockExecutables=true)
 {
  if(IsSymlink(entry))throw new IOException("Символические ссылки в архиве не поддерживаются");
  if(blockExecutables&&IsDangerousExecutable(entry.FullName))throw new IOException("Архив содержит потенциально опасный исполняемый файл: "+Path.GetFileName(entry.FullName));
  Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
  await using var input=entry.Open();
  await using var output=File.Create(destPath);
  var buffer=new byte[65536];
  long fileBytes=0;
  int read;
  while((read=await input.ReadAsync(buffer))>0)
  {
   fileBytes+=read;
   currentTotal+=read;
   if(fileBytes>maxFileBytes)throw new IOException("Файл в архиве превышает допустимый размер");
   if(currentTotal>maxTotalBytes)throw new IOException("Распакованный архив превышает допустимый размер");
   await output.WriteAsync(buffer.AsMemory(0,read));
  }
  return currentTotal;
 }

 public static long ExtractEntrySafe(ZipArchiveEntry entry,string destPath,long currentTotal,long maxTotalBytes,long maxFileBytes=1024L*1024*1024,bool blockExecutables=true)
 {
  if(IsSymlink(entry))throw new IOException("Символические ссылки в архиве не поддерживаются");
  if(blockExecutables&&IsDangerousExecutable(entry.FullName))throw new IOException("Архив содержит потенциально опасный исполняемый файл: "+Path.GetFileName(entry.FullName));
  Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
  using var input=entry.Open();
  using var output=File.Create(destPath);
  var buffer=new byte[65536];
  long fileBytes=0;
  int read;
  while((read=input.Read(buffer,0,buffer.Length))>0)
  {
   fileBytes+=read;
   currentTotal+=read;
   if(fileBytes>maxFileBytes)throw new IOException("Файл в архиве превышает допустимый размер");
   if(currentTotal>maxTotalBytes)throw new IOException("Распакованный архив превышает допустимый размер");
   output.Write(buffer,0,read);
  }
  return currentTotal;
 }

 public static async Task<string> ReadEntryTextSafeAsync(ZipArchiveEntry entry,int maxBytes=2*1024*1024)
 {
  if(IsSymlink(entry))throw new IOException("Символические ссылки в архиве не поддерживаются");
  await using var input=entry.Open();
  using var ms=new MemoryStream();
  var buffer=new byte[16384];
  int total=0,read;
  while((read=await input.ReadAsync(buffer))>0)
  {
   total+=read;
   if(total>maxBytes)throw new IOException("Метаданные архива слишком большие");
   ms.Write(buffer,0,read);
  }
  return Encoding.UTF8.GetString(ms.ToArray());
 }

 public static string ReadEntryTextSafe(ZipArchiveEntry entry,int maxBytes=2*1024*1024)
 {
  if(IsSymlink(entry))throw new IOException("Символические ссылки в архиве не поддерживаются");
  using var input=entry.Open();
  using var ms=new MemoryStream();
  var buffer=new byte[16384];
  int total=0,read;
  while((read=input.Read(buffer,0,buffer.Length))>0)
  {
   total+=read;
   if(total>maxBytes)throw new IOException("Метаданные архива слишком большие");
   ms.Write(buffer,0,read);
  }
  return Encoding.UTF8.GetString(ms.ToArray());
 }

 public static byte[] ReadEntryBytesSafe(ZipArchiveEntry entry,int maxBytes=1024*1024)
 {
  if(IsSymlink(entry))throw new IOException("Символические ссылки в архиве не поддерживаются");
  using var input=entry.Open();
  using var ms=new MemoryStream();
  var buffer=new byte[16384];
  int total=0,read;
  while((read=input.Read(buffer,0,buffer.Length))>0)
  {
   total+=read;
   if(total>maxBytes)throw new IOException("Файл в архиве превышает допустимый размер");
   ms.Write(buffer,0,read);
  }
  return ms.ToArray();
 }

 public static bool IsStrictServerAddress(string? value)
 {
  return !string.IsNullOrWhiteSpace(value)&&value.Length<=255&&Regex.IsMatch(value,@"\A[a-zA-Z0-9.\-\[\]:_]+\z");
 }

 public static bool IsPublicIp(IPAddress address)
 {
  var ip=address.IsIPv4MappedToIPv6?address.MapToIPv4():address;
  if(IPAddress.IsLoopback(ip)||ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.IPv6Any)||ip.Equals(IPAddress.Broadcast))return false;
  var b=ip.GetAddressBytes();
  if(ip.AddressFamily==AddressFamily.InterNetwork)
  {
   if(b[0]==0||b[0]==10||b[0]==127)return false;
   if(b[0]==169&&b[1]==254)return false;
   if(b[0]==172&&b[1]>=16&&b[1]<=31)return false;
   if(b[0]==192&&b[1]==168)return false;
   if(b[0]==100&&b[1]>=64&&b[1]<=127)return false;
   if(b[0]>=224)return false;
   return true;
  }
  if(ip.AddressFamily==AddressFamily.InterNetworkV6)
  {
   if(ip.IsIPv6LinkLocal||ip.IsIPv6SiteLocal||ip.IsIPv6Multicast||ip.IsIPv6Teredo)return false;
   if((b[0]&0xfe)==0xfc)return false;
   return true;
  }
  return false;
 }

 public static async Task<bool> IsSafePublicUriAsync(Uri uri)
 {
  if(uri.Scheme!="https"||string.IsNullOrWhiteSpace(uri.Host)||!string.IsNullOrEmpty(uri.UserInfo))return false;
  var host=uri.Host.ToLowerInvariant();
  if(host is "localhost" or "0.0.0.0"||host.EndsWith(".local")||host.EndsWith(".internal")||host.EndsWith(".localhost"))return false;
  if(IPAddress.TryParse(host,out var literal))return IsPublicIp(literal);
  try
  {
   var addrs=await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
   return addrs.Length>0&&addrs.All(IsPublicIp);
  }
  catch{return false;}
 }

 public static HttpClient CreateSafePublicHttpClient(TimeSpan timeout)
 {
  var handler=new SocketsHttpHandler
  {
   AutomaticDecompression=DecompressionMethods.All,
   AllowAutoRedirect=false,
   UseCookies=false,
   ConnectTimeout=TimeSpan.FromSeconds(5),
   ConnectCallback=async (ctx,ct)=>
   {
    var host=ctx.DnsEndPoint.Host;
    IPAddress[] addrs=IPAddress.TryParse(host,out var literal)?[literal]:await Dns.GetHostAddressesAsync(host,ct).ConfigureAwait(false);
    var safe=addrs.Where(IsPublicIp).ToArray();
    if(safe.Length==0||safe.Length!=addrs.Length)throw new IOException("Заблокировано подключение к локальному или частному адресу");
    Exception? last=null;
    foreach(var ip in safe)
    {
     var socket=new Socket(ip.AddressFamily,SocketType.Stream,ProtocolType.Tcp){NoDelay=true};
     try
     {
      await socket.ConnectAsync(ip,ctx.DnsEndPoint.Port,ct).ConfigureAwait(false);
      return new NetworkStream(socket,ownsSocket:true);
     }
     catch(Exception ex){socket.Dispose();last=ex;}
    }
    throw last??new IOException("Не удалось подключиться к хосту");
   }
  };
  return new HttpClient(handler){Timeout=timeout};
 }

 public static bool IsAllowedDataAssetPath(string absolutePath)
 {
  var decoded=Uri.UnescapeDataString(absolutePath??"").Replace('\\','/');
  if(decoded.Contains("..",StringComparison.Ordinal)||decoded.Contains('\0'))return false;
  var ext=Path.GetExtension(decoded);
  if(decoded.StartsWith("/cache/content-icons/",StringComparison.OrdinalIgnoreCase))
   return string.Equals(ext,".png",StringComparison.OrdinalIgnoreCase);
  if(!decoded.StartsWith("/artwork/",StringComparison.OrdinalIgnoreCase)&&!decoded.StartsWith("/instances/",StringComparison.OrdinalIgnoreCase))return false;
  return !string.IsNullOrEmpty(ext)&&AllowedDataImageExts.Contains(ext);
 }

 public static string SanitizeThemeCss(string? css)
 {
  if(string.IsNullOrEmpty(css))return "";
  var clean=Regex.Replace(css,@"@import\b[^;]*;?","",RegexOptions.IgnoreCase);
  clean=Regex.Replace(clean,@"url\(\s*(?:['""])?\s*(?:https?:|//|javascript:|file:)[^)]*\)", "none", RegexOptions.IgnoreCase);
  clean=Regex.Replace(clean,@"expression\s*\([^)]*\)","",RegexOptions.IgnoreCase);
  return clean;
 }
}
