using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Text; using System.Threading.Tasks;
class Fake : IPage {
    Process p; StreamWriter to; string addr=""; int status; public bool Broken=false;
    public Fake(){ p=Process.Start(new ProcessStartInfo("node","../test/driver.js"){RedirectStandardInput=true,RedirectStandardOutput=true,UseShellExecute=false,StandardOutputEncoding=Encoding.UTF8}); to=new StreamWriter(p.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true}; }
    readonly System.Threading.SemaphoreSlim one=new System.Threading.SemaphoreSlim(1);
    public async Task<string> Send(string json){ await one.WaitAsync(); try{ await to.WriteLineAsync(json); string l=await p.StandardOutput.ReadLineAsync(); var m=Json.Map(l); addr=Json.Str(m,"url"); status=(int)Json.Num(m,"status"); return l.Substring(l.IndexOf(",\"r\":")+5).TrimEnd('}')+(l.EndsWith("}}")?"}":""); } finally{one.Release();} }
    public bool Loading{get{return false;}} public int Status{get{return status;}} public string Failure{get{return null;}} public string Address{get{return addr;}}
    public Task Go(string u){ return Send("{\"do\":\"go\",\"url\":"+Json.Quote(u)+"}"); }
    public Task<string> Js(string c){ return Send("{\"do\":\"js\",\"code\":"+Json.Quote(c)+"}"); }
    public async Task<string> Snapshot(){ if(Broken) throw new Exception("no"); return Json.Read(await Send("{\"do\":\"snap\"}")) as string; }
    public Task Pdf(string f){ File.WriteAllText(f,"%PDF"); return Task.FromResult(0); }
    static readonly byte[] dot=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
    public Task<List<byte[]>> Thumbs(List<int[]> b){ var l=new List<byte[]>(); foreach(var x in b) l.Add(x==null?null:dot); return Task.FromResult(l); }
    public Task<List<byte[]>> Pictures(int w,int h){ return Task.FromResult(new List<byte[]>{new byte[]{1}}); }
    public void End(){ try{p.Kill();}catch(Exception){} }
}
