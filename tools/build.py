"""Build against the installed game's own Mono reference set using Roslyn."""
import os, sys, subprocess, shutil, json, tempfile, hashlib
from pathlib import Path

root = Path(__file__).resolve().parents[1]
os.chdir(root)
build = root/'build'
build.mkdir(exist_ok=True)
managed=Path(os.environ['ROR2_MANAGED']).resolve()
profile=Path(os.environ['BEPINEX']).resolve()
dotnet=os.getenv('DOTNET') or shutil.which('dotnet')
if not dotnet:
    raise SystemExit('Set DOTNET to the dotnet executable')
csc=Path(os.getenv('CSC','csc.dll'))
if not csc.is_file():
    sdk=subprocess.check_output([dotnet,'--list-sdks'],text=True).splitlines()[-1]
    csc=Path(sdk.split('[')[1].strip(']'))/sdk.split()[0]/'Roslyn/bincore/csc.dll'
players=[Path('build/players',n+'.cs') for n in ('StormMesh', 'RocketJet', 'CannonEffects', 'Empowered', 'EmpoweredLoop')]
refs=[*managed.glob('UnityEngine*.dll')]
for name in 'mscorlib System System.Core netstandard RoR2 Rewired_Core Unity.TextMeshPro Unity.Postprocessing.Runtime KinematicCharacterController com.unity.multiplayer-hlapi.Runtime HGCSharpUtils HGUnityUtils Unity.Addressables Unity.ResourceManager'.split():
    refs.append(managed/(name+'.dll'))
refs.extend(profile/'core'/(n+'.dll') for n in ('BepInEx','0Harmony','Mono.Cecil','MonoMod.RuntimeDetour','MonoMod.Utils'))
for name in ('ContentManagement','Prefab','Language','Core'):
    refs.append(next((profile/'plugins'/('RiskofThunder-R2API_'+name)).rglob('R2API.'+name+'.dll')))
dst=build/'Doomfist.dll'
# Roslyn uses mapped output. Stage locally to avoid transient zero-filled
# reads when the project lives on a network share.
with tempfile.TemporaryDirectory() as temp:
    output=Path(temp)/dst.name
    flags=['-target:library','-nostdlib+','-noconfig','-nologo','-langversion:latest','-optimize+','-deterministic+','-out:'+str(output)]
    subprocess.run([dotnet,str(csc),*flags,*['-r:'+str(p) for p in refs],*sorted(Path('src').glob('*.cs')),*sorted(players)],
                   env=dict(os.environ,COMPlus_ReadyToRun='0',DOTNET_ROLL_FORWARD='Major'),check=True)
    plugin=output.read_bytes()
    if not plugin.startswith(b'MZ') or json.loads(Path('manifest.json').read_text())['version_number'].encode() not in plugin:
        raise ValueError('Invalid plugin image or version')
    dst.write_bytes(plugin)
    if dst.read_bytes()!=plugin:
        raise IOError('Plugin copy failed verification')
if 'test' in sys.argv:
    runtimes=subprocess.check_output([dotnet,'--list-runtimes'],text=True).splitlines()
    line=next(line for line in reversed(runtimes) if line.startswith('Microsoft.NETCore.App '))
    version=line.split()[1]
    runtime=Path(line.split('[')[1].strip(']'))/version
    test=build/'Numbers.dll'
    subprocess.run([dotnet,str(csc),'-nologo','-out:'+str(test),*['-r:'+str(lib) for lib in runtime.glob('*.dll')],
                    'tests/Numbers.cs','src/Rules.cs','src/SkillTrack.cs'],check=True,
                   env=dict(os.environ,COMPlus_ReadyToRun='0',DOTNET_ROLL_FORWARD='Major'))
    (build/'Numbers.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{
        'tfm':'net'+version.split('.')[0]+'.0','framework':{'name':'Microsoft.NETCore.App','version':version}}}))
    subprocess.run([dotnet,str(test)],check=True)
    # Execute the same mesh generators as the plugin using the game's vector math.
    checks=build/'geometry'
    checks.mkdir(exist_ok=True)
    core=managed/'UnityEngine.CoreModule.dll'
    shutil.copyfile(core,checks/core.name)
    shutil.copyfile(build/'Numbers.runtimeconfig.json',checks/'OverloadCheck.runtimeconfig.json')
    probe=checks/'OverloadCheck.dll'
    subprocess.run([dotnet,str(csc),'-nologo','-out:'+str(probe),*['-r:'+str(lib) for lib in runtime.glob('*.dll')],
                    '-r:'+str(core),'src/Rules.cs','src/StrikeArt.cs','src/SurgeArt.cs','src/Gauntlet.cs',
                    'src/Plasma.cs','src/MeteorAim.cs','tests/OverloadCheck.cs'],check=True,
                   env=dict(os.environ,COMPlus_ReadyToRun='0',DOTNET_ROLL_FORWARD='Major'))
    subprocess.run([dotnet,str(probe)],check=True)

actual=hashlib.sha256(dst.read_bytes()).hexdigest()
expected=Path("SHA256SUMS").read_text().split()[0]
print('Doomfist.dll SHA-256',actual)
if actual!=expected:
    raise SystemExit("Different DLL. Compare the compiler and referenced assemblies with the reference build.")
print("DLL matches the reference build.")
