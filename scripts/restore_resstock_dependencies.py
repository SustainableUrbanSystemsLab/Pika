"""Restore pinned dependencies for the SDK-free Rhino compiler. SDK builds use NuGet.
Run with Python 3 before build_in_rhino.py. Downloads public NuGet packages only.
"""
from pathlib import Path
import urllib.request
import zipfile
import hashlib

PACKAGES = [('parquet.net','5.2.0','net8.0'),('ironcompress','1.6.3','net8.0'),
            ('microsoft.io.recyclablememorystream','3.0.1','net6.0'),
            ('snappier','1.1.6','net6.0'),('zstdsharp.port','0.8.1','net8.0')]

def restore(root):
    target=Path(root)/'build/resstock-dependencies';target.mkdir(parents=True,exist_ok=True)
    for name,version,framework in PACKAGES:
        package=target/(name+'.'+version+'.nupkg')
        if not package.exists():
            urllib.request.urlretrieve('https://api.nuget.org/v3-flatcontainer/{0}/{1}/{0}.{1}.nupkg'.format(name,version),package)
        with zipfile.ZipFile(package) as z:
            files=[n for n in z.namelist() if n.startswith('lib/'+framework+'/') and n.endswith('.dll')]
            if not files: raise RuntimeError('Missing '+framework+' assembly in '+name)
            for n in files:(target/Path(n).name).write_bytes(z.read(n))
            for n in z.namelist():
                if n.startswith('runtimes/'):
                    out=target/n;out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes(z.read(n))
            (target/(name+'.nuspec')).write_bytes(z.read(next(n for n in z.namelist() if n.endswith('.nuspec'))))
        print(name,version,hashlib.sha256(package.read_bytes()).hexdigest())
    return target
if __name__=='__main__':restore(Path(__file__).resolve().parents[1])
