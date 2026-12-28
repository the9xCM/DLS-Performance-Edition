"""Rebuild the v1.4 keyed plugin in a fresh directory."""
from pathlib import Path
import hashlib,shutil,subprocess,sys,zipfile
def build(tag,out):
 here=Path(__file__).resolve().parent
 src=here.parent/'native'
 code=here/'Kernels'/tag
 if tag!='fused8':raise ValueError(tag)
 out=out.resolve()
 out.mkdir(exist_ok=False,parents=True)
 with zipfile.ZipFile(here/'Profiles.zip') as z:
  for name in ('small','wide',tag):
   (out/(name+'.gcda')).write_bytes(z.read(name+'.gcda'))
 def compile(src,profiles,d):
  subprocess.run([sys.executable,src/'keyed/build_router.py',profiles,d],check=True)
 compile(src,out,out/'v6')
 modified=out/'candidate'
 shutil.copytree(src/'keyed',modified/'keyed')
 shutil.copy(src/'dls_ir_abi.h',modified)
 shutil.copy(code/'dls_sim_native.c',modified/'keyed')
 shutil.copy(out/'small.gcda',modified)
 shutil.copy(out/(tag+'.gcda'),modified/'wide.gcda')
 compile(modified,modified,out/'pair')
 obj=Path(shutil.which('gcc')).with_name('objcopy.exe')
 symbols=['contract','session_contract','step','reorder','run_session','has_retained_evaluator','materialize_session']
 assert (out/'v6/session_types.h').read_bytes()==(out/'pair/session_types.h').read_bytes()
 subprocess.run([obj,*['--redefine-sym=wide_dls_scalar_'+k+'=tuned_dls_scalar_'+k for k in symbols],out/'pair/wide/private.o',out/'v6/tuned.o'],check=True)
 shutil.copy(here/'Kernels/router.c',out/'v6')
 subprocess.run('gcc -std=c11 -O3 -Wall -Wextra -Werror -march=x86-64 -mtune=znver3 -shared -Wl,--no-insert-timestamp small/private.o wide/private.o tuned.o router.c -o dls_sim_keyed.dll'.split(),cwd=out/'v6',check=True)
 dll=out/'dls_sim_keyed.dll'
 shutil.copy(out/'v6'/dll.name,dll)
 digest=hashlib.sha256(dll.read_bytes()).hexdigest()
 print(tag,dll,digest)
 if digest!=(code/'expected.sha256').read_text().strip():raise RuntimeError('DLL hash mismatch')
if __name__=='__main__':build(sys.argv[1],Path(sys.argv[2]))
