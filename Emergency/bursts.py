from pathlib import Path
import shutil,subprocess,os
out=Path('bursts')
out.mkdir(exist_ok=True)
shutil.copy('boundary/Edge.csproj',out)
s=Path('boundary/Program.cs').read_text()
s=s[:s.index(' int faults=0;')]+''' if(folder=="edgeProject")continue;
 int ticks=0;
 foreach(int lag in new[]{1,83,99,44,1,99,98,17,93,200,255,1000}){
  foreach(var m in new[]{a,b})
   for(int k=0;k<m.RootInputCount;k++)m.SetRootInput(k,folder.StartsWith("rings")?1u:(uint)((ticks+k)&1));
  for(int i=0;i<lag;i++)a.Step();
  b.StepBatch(lag);
  ticks+=lag;
  if(Read(a)!=Read(b))throw new Exception($"Diverged {chip} at {start}+{ticks}");
  pairs++;
 }
 var z=b.GetMetrics();
 Console.WriteLine($"{chip} start={start} frame={b.SimulationFrame} elapsed={z.TotalSteps-start} native={z.NativeSteps}");
 if(z.TotalSteps!=start+ticks||z.NativeSteps!=ticks)missing++;
 }
}
Console.WriteLine($"matched={pairs} nativeContinuityFailures={missing}");
return missing==0?0:1;
'''
(out/'Program.cs').write_text(s)
subprocess.run(['dotnet','build',out,'-c','Release'],check=True)
host=out/'bin/Release/net10.0'
for f in Path('consumer/DigitalLogicSimulator_Data/Plugins/x86_64').glob('dls_sim*.dll'):shutil.copy(f,host)
for mode,session in [('1','1'),('auto','1'),('0','1'),('auto','0')]:
 with open(f'raw/bursts-{mode}-{session}.txt','w') as f:
  subprocess.run(['dotnet',host/'Edge.dll'],env=os.environ|dict(DLS_DEV_ORDERED_WORKLIST=mode,DLS_DEV_NATIVE_SESSION=session),stdout=f,stderr=subprocess.STDOUT,check=True)
