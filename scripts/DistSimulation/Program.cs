using System.Security;
using System.Text.Json;
using Msl.Updater.Security;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using V = Msl.Updater.Security.UpdateSignatureVerifier;

var dir = Path.GetFullPath(args[1]);
var path = Directory.GetFiles(dir, "*.exe").Single();
var name = Path.GetFileName(path);
var version = name[4..^12]; // MSL-...-win-x64.exe
var build = long.Parse(args[2]);
var now = DateTimeOffset.UtcNow;
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
string At(string n) => Path.Combine(dir,n);
byte[] Read(string n) => File.ReadAllBytes(At(n));
string Pem(Ed25519PrivateKeyParameters k) => System.Security.Cryptography.PemEncoding.WriteString(
    "PUBLIC KEY", SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(k.GeneratePublicKey()).GetDerEncoded());
void WriteSigned(string n, object value, Ed25519PrivateKeyParameters key) {
    var bytes = JsonSerializer.SerializeToUtf8Bytes(value,json);
    File.WriteAllBytes(At(n), bytes);
    File.WriteAllBytes(At(n+".sig"), V.SignRawBytes(bytes,key));
}
var source=File.ReadAllText(At("source.txt")).Trim();
var request=$"dev-{build}";
var digest=(string n)=>V.ComputeSha256Hex(At(n));
if (args[0]=="sign") {
    var random = new SecureRandom();
    var root = new Ed25519PrivateKeyParameters(random);
    var key = new Ed25519PrivateKeyParameters(random);
    var from = now.AddMinutes(-5).ToString("O");
    var to = now.AddDays(7).ToString("O");
    File.WriteAllText(At("test-root.pem"), Pem(root));
    WriteSigned("test-trust.json", new TrustMetadata(1,"msl",1,"test-root",from,to,
        new[]{new AuthorizedKey("test-dev","development",Pem(key),from,to)},Array.Empty<string>()), root);
    WriteSigned("update.json",new UpdateManifest(1,"msl","dev",version,build,from,to,
        "test-dev","windows","x64",name,new FileInfo(path).Length,V.ComputeSha256Hex(path)),key);
    WriteSigned("identity.json",new {source,request,manifest=digest("update.json"),files=digest(name+".files.tsv")},key);
    return;
}
var trust=Read("test-trust.json");
var ts=Read("test-trust.json.sig");
var raw=Read("update.json");
var sig=Read("update.json.sig");
var pin=V.ParsePublicKeyPem(File.ReadAllText(At("test-root.pem")));
UpdateManifest Check(long current, string channel="dev", bool production=false) =>
    V.VerifyUpdate(trust,ts,production?V.ParsePublicKeyPem(MslPinnedKeys.RootPublicKeyPem):pin,
        1,raw,sig,channel=="dev"?UpdateEnvironment.Development:UpdateEnvironment.Production,
        channel,"windows","x64",current,path,now);
void Reject(string label, Action test) {
    try { test(); } catch(SecurityException) { Console.WriteLine("PASS reject "+label); return; }
    throw new Exception("Unexpected acceptance: "+label);
}
var m=Check(build-1);
if(m.BuildNumber!=build || m.Version!=version || m.FileName!=name) throw new Exception("Binding mismatch");
Console.WriteLine($"PASS dev {version} build={build} sha256={m.Sha256} bytes={m.FileSize}");
var delegated=V.VerifyTrustMetadata(trust,ts,pin,1,now).AuthorizedKeys.Single(k=>k.KeyId==m.KeyId);
var identity=Read("identity.json");
if(!V.VerifyRawBytes(identity,Read("identity.json.sig"),V.ParsePublicKeyPem(delegated.PublicKeyPem)) ||
   !identity.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(new {source,request,manifest=digest("update.json"),files=digest(name+".files.tsv")},json)))
   throw new Exception("Source or manifest mismatch");
Console.WriteLine("PASS signed source and payload index "+source);
if(args[0]=="verify") {
    foreach(var channel in new[]{"stable","beta"}) {
        Reject(channel+" production root",()=>Check(0,channel,true));
        Reject(channel+" environment",()=>Check(0,channel));
    }
    Reject("same version + build",()=>Check(build));
    Reject("downgrade",()=>Check(build+1));
    raw[0]^=1; Reject("manifest",()=>Check(0)); raw[0]^=1;
    sig[0]^=1; Reject("signature",()=>Check(0)); sig[0]^=1;
    ts[0]^=1; Reject("trust signature",()=>Check(0)); ts[0]^=1;
    // Modify a disposable copy only.
    var copy=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),name);
    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
    File.Copy(path,copy);
    using(var stream=File.OpenWrite(copy)) stream.WriteByte(0);
    var original=path;
    path=copy; Reject("EXE",()=>Check(0)); path=original;
    Check(build-1);
}
