"""Build the two profiled evaluators and the native policy as one Windows x64 DLL.

Usage: python build_router.py TRAINING_DIRECTORY FRESH_OUTPUT_DIRECTORY
Training inputs are small.gcda and wide.gcda from UnitySource.zip.
Both translation units use the same ABI and effect definitions.
"""
from pathlib import Path
import shutil
import subprocess
import sys

def declarations(source):
    # Pull the existing ABI declarations from both compiled sources. Fail
    # closed if the two engines no longer agree on the command or context.
    text = source.read_text()
    start = text.index('typedef struct {\n    int32_t steps, frame')
    end = text.index('EXPORT uint32_t dls_scalar_session_contract', start)
    return text[:text.index('typedef int32_t (*scalar_entry)')] + text[start:end]

def build(profiles, output):
    source = Path(__file__).resolve().parent
    output.mkdir(parents=True, exist_ok=False)
    gcc = Path(shutil.which('gcc'))
    objcopy = gcc.with_name('objcopy.exe')
    flags = ['-std=c11', '-O3', '-Wall', '-Wextra', '-Werror', '-march=x86-64', '-mtune=znver3']
    stem = 'dls_sim_native.dll-dls_sim_native'
    entries = ('contract', 'session_contract', 'has_retained_evaluator',
               'step', 'reorder', 'materialize_session', 'run_session')
    abi = []
    for tag, engine in [('small', source / 'compact'), ('wide', source)]:
        folder = output / tag
        folder.mkdir()
        for f in [engine / 'dls_sim_native.c', source / 'dls_scalar_effects.inc',
                  source.parent / 'dls_ir_abi.h']:
            shutil.copy(f, folder)
        abi.append(declarations(folder / 'dls_sim_native.c'))
        shutil.copy(profiles / (tag + '.gcda'), folder / (stem + '.gcda'))
        subprocess.run([gcc, *flags, '-fno-tree-vectorize', '-fno-tree-slp-vectorize',
                        '-fprofile-use', '-fprofile-correction', '-c', 'dls_sim_native.c',
                        '-o', stem + '.o'], cwd=folder, check=True)
        # Rename after PGO so the original profile keys remain valid. Only
        # the policy translation unit owns the public entry points.
        aliases = ['--redefine-sym=dls_scalar_' + n + '=' + tag + '_dls_scalar_' + n
                   for n in entries]
        subprocess.run([objcopy, '--remove-section=.drectve', *aliases, stem + '.o',
                        'private.o'], cwd=folder, check=True)
    if abi[0] != abi[1]:
        raise ValueError('Native engine declarations differ')
    (output / 'session_types.h').write_text(abi[0])
    shutil.copy(source / 'router.c', output)
    shutil.copy(source.parent / 'dls_ir_abi.h', output)
    subprocess.run([gcc, *flags, '-shared', '-Wl,--no-insert-timestamp', 'small/private.o',
                    'wide/private.o', 'router.c', '-o', 'dls_sim_keyed.dll'],
                   cwd=output, check=True)

if __name__ == '__main__':
    build(Path(sys.argv[1]), Path(sys.argv[2]))
