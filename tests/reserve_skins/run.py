#!/usr/bin/env python3
"""Exercise cooperative reserve transfers and production texture repair with controlled Unity IO."""
from pathlib import Path
import argparse, json, os, shutil, subprocess, tempfile
here = Path(__file__).resolve().parent
source = here.parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--dotnet', default=os.environ.get('DOTNET', 'dotnet'))
args = parser.parse_args()
dotnet = shutil.which(args.dotnet) or str(Path(args.dotnet).resolve())
version, location = subprocess.check_output([dotnet, '--list-sdks'], text=True).splitlines()[-1].rsplit(' [', 1)
sdk = Path(location.rstrip(']'))
framework = sorted((sdk.parent/'packs'/'Microsoft.NETCore.App.Ref').iterdir(), key=lambda p: tuple(map(int, p.name.split('.'))))[-1]
refs = next((framework/'ref').iterdir())
with tempfile.TemporaryDirectory(prefix='local8-reserve-') as folder:
    out = Path(folder)
    options = ['-nologo', '-target:exe', '-langversion:latest', '-optimize+', '-out:' + str(out/'Test.dll')]
    options += ['-r:' + str(p) for p in sorted(refs.glob('*.dll'))]
    skin = (source/'src/Core/SkinBridge.cs').read_text()
    start = skin.index('private static readonly int mainTex')
    end = skin.index('internal static Texture2D DefaultTexture', start)
    (out/'Skin.cs').write_text('using UnityEngine; using tk2dSprite=UnityEngine.Sprite; using MaterialPropertyBlock=UnityEngine.Block; namespace KO.HollowKnight8; internal static partial class SkinBridge {' + skin[start:end] + skin[skin.index('private static void ApplyCurrentAtlas'):skin.index('private static void Register(')] + '}')
    options += [str(here/'Test.cs'), str(out/'Skin.cs')]
    options += [str(source/'src/Core'/f) for f in ('SoulReserve.cs','RecoveryRules.cs')]
    (out/'test.rsp').write_text('\n'.join('"'+s+'"' for s in options))
    (out/'Test.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {'tfm': refs.name, 'framework': {'name': 'Microsoft.NETCore.App', 'version': framework.name}}}))
    subprocess.run([dotnet, str(sdk/version/'Roslyn/bincore/csc.dll'), '@'+str(out/'test.rsp')], check=True)
    subprocess.run([dotnet, str(out/'Test.dll')], check=True)
