import sys, zipfile, time
from pathlib import Path
root = Path(sys.argv[1]); dest = Path(sys.argv[2])
order = [
 "APACHE-2.0.txt","Autosu.exe",
 "DOTNET-LICENSE.txt","DOTNET-NOTICES.txt",
 "indexer/Autosu.Lazer.Index.dll","indexer/MongoDB.Bson.dll","indexer/realm-wrappers.dll","indexer/Realm.dll","indexer/Remotion.Linq.dll",
 "MONGODB-LICENSE.md","README.md","THIRD_PARTY.md",
 "vendor/tosu/DEPENDENCY-NOTICES.txt","vendor/tosu/GPL-3.0.txt","vendor/tosu/LICENSE","vendor/tosu/MODIFICATIONS.md","vendor/tosu/SOURCE.zip","vendor/tosu/tosu.exe",
 "使用说明.txt","免责声明.txt",
]
files = sorted(p.relative_to(root).as_posix() for p in root.rglob('*') if p.is_file())
assert set(files)==set(order), (sorted(set(files)-set(order)), sorted(set(order)-set(files)))
with zipfile.ZipFile(dest,'w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    for rel in order:
        src = root/rel
        info = zipfile.ZipInfo(str(Path('AutOsu')/rel), date_time=time.localtime(src.stat().st_mtime)[:6])
        info.compress_type = zipfile.ZIP_DEFLATED
        info.external_attr = 0o644 << 16
        z.writestr(info, src.read_bytes(), compresslevel=9)
print('written', dest.name, dest.stat().st_size, 'bytes,', len(order), 'entries (no signature files, no changelog)')
