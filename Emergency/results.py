from pathlib import Path
import statistics as st, math,csv,re,json
def stats(samples):
 s=sorted(samples)
 return [round(x,2) for x in [len(s),st.mean(s),st.median(s),s[math.ceil(len(s)*.01)-1],s[math.ceil(len(s)*.001)-1],s[0]]]
def windows(p):
 v=[];e=n=0;dur=0;longest=0;events=0
 with (p/'run.csv').open() as f:
  for row in csv.DictReader(f):
   t=float(row['elapsed']);total=int(row['steps'])
   if t-e>=.100:
    assert total>=n
    v.append((total-n)/(t-e))
    if v[-1]<15000:
     if dur<1<=dur+(t-e):events+=1
     dur+=t-e
    else:dur=0
    longest=max(longest,dur)
    e=t;n=total
 txt=(p/'run.txt').read_text()
 counts=[int(x) for x in re.findall(r'count=(\d+)',txt)]
 sec=float(re.search(r'seconds=([\d.]+)',txt)[1])
 frames=int(re.search(r'frames=(\d+)',txt)[1])
 if counts:assert len(counts)==2 and counts[1]>counts[0] and txt.count('status=0')==2
 return v,[round(sec,3),round(total/sec,2),round(frames/sec,2),round((counts[1]-counts[0])/sec,1) if counts else '',events,round(longest,4)]
out=[['label','n','mean','median','p1','p0.1','min','seconds','totalSPS','FPS','packetsPerSecond','events','longestLowSeconds']]
for task in ('matched-Hydro','matched-Thermal','Idle','checkHydro','checkIdle','Hydro-long'):
 for arm in (['old','control','fix'] if task.startswith('check') else ['before','after'] if task!='Hydro-long' else ['']):
  pool=[]
  for p in sorted(Path('runs').glob(task+'-*-'+arm if arm else task)):
   if not (p/'run.txt').exists():continue
   v,other=windows(p)
   pool.extend(v)
   out.append([p.name,*stats(v),*other])
  if pool and arm:out.append([task+'-'+arm,*stats(pool)])
for row in out:print(*row)
with Path('raw/summary.csv').open('w',newline='') as f:csv.writer(f).writerows(out)
with Path('raw/flight.txt').open('w') as f:
 for name in ['witness','wrappedHydro','wrappedThermal','cappedHydro','finalReplay']:
  p=Path('runs',name,'run.flight.csv')
  if not p.exists():continue
  v=list(csv.DictReader(p.open()))
  lo=next(i for i,r in enumerate(v) if int(r['frame'])<0)
  def speed(a,b):return (int(b['total'])-int(a['total']))*1000/(float(b['time'])-float(a['time']))
  print(name,'before',stats([speed(a,b) for a,b in zip(v[lo-21:lo-1],v[lo-20:lo])]),'after',stats([speed(a,b) for a,b in zip(v[lo:],v[lo+1:])]),'duration',(float(v[-1]['time'])-float(v[lo]['time']))/1000,'mean by time',speed(v[lo],v[-1]),file=f)
  for r in (v[lo-1],v[lo],v[-1]):print(' '.join(k+'='+r[k] for k in ('frame','total','native','managed','mode','transitions','plans','target','gc','ack','faults','ram','rom','visited') if k in r),file=f)
  if name!='witness':assert int(v[-1]['managed'])==0 and int(v[-1]['native'])==int(v[-1]['total'])-(int(v[0]['total'])-int(v[0]['native']))

