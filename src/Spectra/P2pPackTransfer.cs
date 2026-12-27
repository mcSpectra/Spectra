using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;

namespace Spectra;

public sealed class P2pPackTransfer(Store store,GameService game,InstanceArchive archives)
{
 sealed class ExportSession{public required string Path;public required long TotalBytes;public required string Sha256;}
 sealed class ReceiveSession{public required string Path;public required string ExpectedSha256;public long ReceivedBytes;public required FileStream Stream;}

 readonly ConcurrentDictionary<string,ExportSession> exports=new();
 readonly ConcurrentDictionary<string,ReceiveSession> receives=new();

 string TempDir()
 {
  var dir=Path.Combine(store.Root,"cache","p2p-packs");
  Directory.CreateDirectory(dir);
  return dir;
 }

 public async Task<object> PrepareExport(string requestedId)
 {
  if(!store.Config.Preferences.AllowFriendPackRequests)
   throw new IOException("Запросы сборок отключены в настройках");
  if(exports.Count>=4)
   throw new IOException("Слишком много активных отправок сборок");
  var id=requestedId;
  if(string.IsNullOrWhiteSpace(id))
   id=game.Running.Keys.FirstOrDefault(k=>k!="vanilla")??store.Config.SelectedInstance;
  if(string.IsNullOrWhiteSpace(id)||id=="vanilla")
   throw new IOException("Нет активной сборки для передачи");
  var inst=store.Get(id);
  var transferId=Guid.NewGuid().ToString("N");
  var zipPath=Path.Combine(TempDir(),"send-"+transferId+".zip");
  await archives.Export(inst.Id,zipPath,worlds:false,target:"prism",allowRunning:true);
  var info=new FileInfo(zipPath);
  string sha;
  await using(var fs=File.OpenRead(zipPath))
   sha=Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
  exports[transferId]=new ExportSession{Path=zipPath,TotalBytes=info.Length,Sha256=sha};
  return new{transferId,instanceName=inst.Name,version=inst.Version,loader=inst.Loader,totalBytes=info.Length,sha256=sha};
 }

 public async Task<object> ReadChunk(string transferId,long offset,int length)
 {
  if(!exports.TryGetValue(transferId,out var session)||!File.Exists(session.Path))
   throw new IOException("Сессия передачи не найдена");
  if(offset<0||offset>=session.TotalBytes)
   throw new IOException("Некорректное смещение блока");
  var size=Math.Clamp(length,1024,24576);
  var buf=new byte[size];
  await using var fs=new FileStream(session.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
  fs.Seek(offset,SeekOrigin.Begin);
  var read=await fs.ReadAsync(buf.AsMemory(0,size));
  var eof=offset+read>=session.TotalBytes;
  return new{data=read>0?Convert.ToBase64String(buf,0,read):"",read,eof};
 }

 public void CloseExport(string transferId)
 {
  if(exports.TryRemove(transferId,out var session))
  {
   try{if(File.Exists(session.Path))File.Delete(session.Path);}catch{}
  }
 }

 public object BeginReceive(string transferId,string sha256)
 {
  if(string.IsNullOrWhiteSpace(transferId)||transferId.Length>64||!transferId.All(char.IsLetterOrDigit))
   throw new IOException("Неверный идентификатор передачи");
  if(string.IsNullOrWhiteSpace(sha256)||sha256.Length!=64||!sha256.All(Uri.IsHexDigit))
   throw new IOException("Отправитель не передал корректную контрольную сумму SHA-256");
  if(receives.Count>=2&&!receives.ContainsKey(transferId))
   throw new IOException("Уже идёт приём двух сборок");
  CancelReceive(transferId);
  var zipPath=Path.Combine(TempDir(),"recv-"+transferId+".zip");
  var fs=new FileStream(zipPath,FileMode.Create,FileAccess.Write,FileShare.None);
  receives[transferId]=new ReceiveSession{Path=zipPath,ExpectedSha256=sha256.ToLowerInvariant(),Stream=fs};
  return new{ok=true};
 }

 public async Task<object> WriteChunk(string transferId,string base64)
 {
  if(!receives.TryGetValue(transferId,out var session))
   throw new IOException("Сессия приёма не найдена");
  if(string.IsNullOrEmpty(base64)||base64.Length>65536)
   throw new IOException("Неверный размер блока данных");
  var bytes=Convert.FromBase64String(base64);
  if(session.ReceivedBytes+bytes.Length>4L*1024*1024*1024)
   throw new IOException("Размер архива превышает 4 ГиБ");
  await session.Stream.WriteAsync(bytes);
  session.ReceivedBytes+=bytes.Length;
  return new{receivedBytes=session.ReceivedBytes};
 }

 public async Task<Instance> CommitReceive(string transferId)
 {
  if(!receives.TryRemove(transferId,out var session))
   throw new IOException("Сессия приёма не найдена");
  await session.Stream.FlushAsync();
  await session.Stream.DisposeAsync();
  try
  {
   if(string.IsNullOrWhiteSpace(session.ExpectedSha256)||session.ExpectedSha256.Length!=64)
    throw new IOException("Отсутствует контрольная сумма архива");
   await using(var fs=File.OpenRead(session.Path))
   {
    var actual=Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
    if(!string.Equals(actual,session.ExpectedSha256,StringComparison.OrdinalIgnoreCase))
     throw new IOException("Контрольная сумма архива не совпала");
   }
   return await archives.Import(session.Path);
  }
  finally
  {
   try{if(File.Exists(session.Path))File.Delete(session.Path);}catch{}
  }
 }

 public void CancelReceive(string transferId)
 {
  if(receives.TryRemove(transferId,out var session))
  {
   try{session.Stream.Dispose();}catch{}
   try{if(File.Exists(session.Path))File.Delete(session.Path);}catch{}
  }
 }
}
