using System.Reflection;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Core.Simulation.Backends;
using DLS.Core.Simulation.Reference;
using System.Text.Json;
var opts=new JsonSerializerOptions{IncludeFields=true};
var old=args.Contains("old");
int pairs=0,missing=0;
foreach(var (folder,chip) in new[]{("edgeProject","Outer08"),("stockMain","ALU-8"),("rings/FEEDBACK-MIXED","FEEDBACK-MIXED"),("rings/FEEDBACK-LONG","FEEDBACK-LONG"),("stockMain","BuzzTest"),("stockMain","ADDER-8")}) {
 var p=ProjectRepository.LoadFromDirectory(folder);
 var root=p.Library.GetChipDescription(chip);
 foreach(long start in new long[]{2147483450L,4294967100L,6442450880L}){
 var opt=new SimulationOptions{Seed=113,StepsPerClockTransition=9};
 using var a=new ReferenceSimulationBackend().CreateInstance(root,p.Library,opt);
 using var b=new NativeScalarBackend().CreateInstance(root,p.Library,opt);
 foreach(var m in new[]{a,b}){
  var state=m.GetType().GetProperty(m==a?"EditHost":"State",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m);
  state.GetType().GetField("SimulationFrame").SetValue(state,unchecked((int)start));
  state.GetType().GetField("TotalSteps").SetValue(state,start);
 }
 string Read(ISimulationInstance s){
  var snapshot=s.CaptureSnapshot();snapshot.BackendKind=default;
  return JsonSerializer.Serialize(snapshot,opts);
 }
 int faults=0;
 for(int i=0;i<420;i++){
  foreach(var m in new[]{a,b}){
   if(folder=="edgeProject"){
    uint addr=i==199||i==300?257u:i>=100&&i<150?256u:1;
    uint[] input=[addr,i>=100&&i<150?0u:37u,1,i==52?1u:0u,(uint)(i%33<21?1:0)];
    for(int j=0;j<5;j++)m.SetRootInputByPinId(1000+j,input[j]);
    if(i==47||i==83||i==245)foreach(int id in new[]{2,3,4}){
     if(!m.TryReadSubChipInternalState(id,out var words))throw new Exception("read");
     words[id==2?1:id==3?1:37]=id==3?5u:188u;
     if(!m.TryUpdateSubChipInternalState(id,words))throw new Exception("edit");
    }
   }else for(int k=0;k<m.RootInputCount;k++)m.SetRootInput(k,folder.StartsWith("rings")?1u:(uint)((i+k)&1));
   try{m.Step();}catch(IndexOutOfRangeException){faults++;}
  }
  string l=Read(a),r=Read(b);
  if(l!=r){File.WriteAllText("raw/left.json",l);File.WriteAllText("raw/right.json",r);throw new Exception($"Diverged {chip} start={start} at attempt {i}");}
  pairs++;
 }
 var z=b.GetMetrics();
 Console.WriteLine($"{chip} start={start} frame={b.SimulationFrame} elapsed={z.TotalSteps-start} native={z.NativeSteps} faults={faults}");
 if(z.TotalSteps!=start+420||z.NativeSteps!=420-faults/2)missing++;
 if(old)break;
 }
 if(old)break;
}
Console.WriteLine($"matched={pairs} nativeContinuityFailures={missing}");
return missing==0?0:1;
