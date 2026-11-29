"""Version-independent Tsukihime PC Mod installation. Python 3.11+, stdlib only."""
from pathlib import Path, PurePosixPath
import argparse, hashlib, json, os, re, shutil, sys, tempfile, uuid

RECEIPT = 'conversion-receipt.json'
def require(ok, message):
    if not ok: raise ValueError(message)
def read(path): return json.loads(Path(path).read_text(encoding='utf-8-sig'))
def write(path, value): Path(path).write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding='utf-8')
def sha(path):
    with Path(path).open('rb') as stream: return hashlib.file_digest(stream, 'sha256').hexdigest()
def digest(value): return isinstance(value, str) and re.fullmatch('[0-9a-fA-F]{64}', value) is not None
def relative(value):
    require(isinstance(value,str) and value and '\\' not in value and ':' not in value and '\0' not in value, 'Unsafe relative path')
    require(not value.startswith('/') and all(x not in ('', '.', '..') for x in value.split('/')), 'Unsafe relative path')
    return PurePosixPath(value)
def no_link(path):
    path=Path(path)
    if path.exists() or path.is_symlink():
        stat=path.lstat()
        require(not path.is_symlink() and not getattr(stat,'st_file_attributes',0)&1024, 'Links/reparse points are not accepted: '+str(path))
    return path
def root(path): return Path(path).expanduser().resolve()
def child(base, name):
    parts=relative(name).parts; result=Path(base)
    for part in parts: result=no_link(result/part)
    return result
def tree(path):
    no_link(path)
    for item in Path(path).rglob('*'): no_link(item)
def cleanup(path, parent, prefix):
    require(path.resolve().parent==parent.resolve() and path.name.startswith(prefix), 'Unsafe temporary cleanup')
    tree(path); shutil.rmtree(path)
def base_identity(game):
    path=child(root(game),'Runtime/Tsukihime_Data/StreamingAssets/game.pak')
    with path.open('rb') as stream: header=stream.read(76)
    require(len(header)==76 and header[:8]==b'TSUKIPK2', 'Not a supported PC resource container')
    return dict(bytes=path.stat().st_size,headerSha256=hashlib.sha256(header).hexdigest())
def manifest(value):
    fields={'format','id','name','version','language','baseChapterSha256','enabled'}
    require(isinstance(value,dict) and set(value)==fields and value['format']==1, 'Unsupported mod manifest schema')
    require(isinstance(value['id'],str) and re.fullmatch('[a-z0-9][a-z0-9._-]{0,63}',value['id']), 'Unsafe mod id')
    require(not value['id'].endswith('.') and not re.fullmatch(r'(con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\..*)?',value['id']), 'Reserved Windows mod id')
    require(isinstance(value['name'],str) and value['name'].strip() and len(value['name'])<=200 and isinstance(value['version'],str) and value['version'].strip() and len(value['version'])<=64, 'Invalid mod metadata')
    require(isinstance(value['language'],str) and re.fullmatch('[A-Za-z0-9._-]{1,35}',value['language']), 'Invalid language token')
    require(type(value['enabled']) is bool and digest(value['baseChapterSha256']), 'Invalid enabled/base chapter fields')
    return {k:v for k,v in value.items() if k!='enabled'}
def check_identity(identity):
    require(isinstance(identity,dict) and set(identity)=={'bytes','headerSha256'} and type(identity['bytes']) is int and identity['bytes']>=76 and digest(identity['headerSha256']), 'Invalid base identity')
def verify_mod(source, game=None, legacy_profile=None):
    source=root(source);tree(source);m=read(child(source,'mod.json'));fixed=manifest(m)
    receipt_path=source/RECEIPT
    r=read(receipt_path) if receipt_path.is_file() else None
    if legacy_profile is not None:
        r=read(legacy_profile) if not isinstance(legacy_profile,dict) else legacy_profile
        require(r.get('format') in (1,2) and r.get('mod')==fixed, 'Legacy profile manifest mismatch')
    require(isinstance(r,dict) and r.get('format') in (1,2), 'Missing receipt; supply an explicit trusted legacy profile')
    # Old conversion receipts have no immutable manifest object. Accept their
    # original manifest bytes, or an explicit profile after a language toggle.
    if 'mod' in r: require(r['mod']==fixed, 'Manifest changed beyond enabled/JSON formatting')
    else: require(r.get('files',{}).get('mod.json')==sha(source/'mod.json'), 'Old receipt needs a legacy profile after manifest changes')
    check_identity(r['baseIdentity'])
    if game is not None: require(base_identity(game)==r['baseIdentity'], 'Game version does not match this Mod')
    files=r.get('files');require(isinstance(files,dict) and {'mod.pak','mod.json'}<=set(files), 'Incomplete Mod receipt')
    require(len({n.casefold() for n in files})==len(files), 'Case-colliding Mod paths')
    for name,value in files.items():
        p=relative(name)
        require(len(p.parts)==1 and (name in ('mod.pak','mod.json') or p.suffix.lower() in ('.txt','.md','.pdf')), 'Only resource pack, manifest and notices may be installed')
        require(digest(value), 'Invalid file checksum')
        require(name=='mod.json' or sha(child(source,name))==value.lower(), 'Damaged Mod file: '+name)
    expected=set(files)|({RECEIPT} if receipt_path.exists() else set())
    require({p.name for p in source.iterdir()}==expected, 'Unexpected or missing Mod files')
    with (source/'mod.pak').open('rb') as stream: require(stream.read(8)==b'TSUKIPK2', 'Unsupported Mod pack format')
    normalized=dict(r,format=2,mod=fixed,files={n:sha(source/n) for n in files})
    return normalized
def installed(game, mod_id):
    mods=child(game,'Mods'); found=[]
    if mods.exists():
        for folder in mods.iterdir():
            no_link(folder)
            if folder.is_dir() and (folder/'mod.json').exists():
                no_link(folder/'mod.json');m=read(folder/'mod.json');manifest(m)
                if m['id']==mod_id: found.append(folder)
    require(len(found)<=1, 'Duplicate installed Mod id; resolve it first')
    return found[0] if found else None
def reserve_backup(game, mod_id, receipt):
    backups=child(game,'ModBackups');backups.mkdir(exist_ok=True)
    records=child(backups,'records');records.mkdir(exist_ok=True)
    target=backups/(mod_id+'-'+uuid.uuid4().hex)
    write(records/(target.name+'.json'),receipt)
    return target
def install(source, game, legacy_profile=None):
    source=root(source);game=root(game);receipt=verify_mod(source,game,legacy_profile if not (source/RECEIPT).exists() else None);mod_id=receipt['mod']['id'];mods=child(game,'Mods')
    target=installed(game,mod_id) or child(mods,mod_id)
    if mods.exists():
        for folder in mods.iterdir():
            no_link(folder)
            if folder!=target and (folder/'mod.json').exists():
                no_link(folder/'mod.json');require(not read(folder/'mod.json').get('enabled',True), 'Disable/move other enabled Mods before installation: '+folder.name)
    old=verify_mod(target,game,legacy_profile) if target.exists() else None
    mods.mkdir(exist_ok=True);stage=Path(tempfile.mkdtemp(prefix='.mod-stage-',dir=game));backup=None
    try:
        shutil.copytree(source,stage/'payload');write(stage/'payload'/RECEIPT,receipt);verify_mod(stage/'payload',game)
        if old is not None: backup=reserve_backup(game,mod_id,old);os.replace(target,backup)
        try: os.replace(stage/'payload',target)
        except BaseException:
            if backup is not None:
                os.replace(backup,target)
                child(backup.parent,'records/'+backup.name+'.json').unlink()
            raise
    finally: cleanup(stage,game,'.mod-stage-')
    return dict(installed=True,id=mod_id,directory=str(target),backup=str(backup) if backup else None,settingsChanged=False)
def uninstall(game, mod_id, legacy_profile=None):
    game=root(game);target=installed(game,mod_id);require(target is not None, 'Mod is not installed')
    receipt=verify_mod(target,game,legacy_profile);backup=reserve_backup(game,mod_id,receipt);os.replace(target,backup)
    return dict(uninstalled=True,id=mod_id,backup=str(backup),settingsChanged=False)
def rollback(game, backup):
    game=root(game);backup=root(backup);require(backup.parent==child(game,'ModBackups'), 'Backup must belong to this game')
    record=child(backup.parent,'records/'+backup.name+'.json');receipt=verify_mod(backup,game,record)
    # Normalize legacy backups in a private staging tree, never edit originals.
    stage=Path(tempfile.mkdtemp(prefix='.mod-rollback-',dir=game))
    try:
        shutil.copytree(backup,stage/'payload');write(stage/'payload'/RECEIPT,receipt)
        return install(stage/'payload',game)
    finally: cleanup(stage,game,'.mod-rollback-')
def parser():
    p=argparse.ArgumentParser(description=__doc__);sub=p.add_subparsers(dest='action',required=True)
    for action in ('install','uninstall','rollback','check','inspect-game'):
        q=sub.add_parser(action);q.add_argument('--game',required=action!='check')
        if action in ('install','check'):q.add_argument('--mod',required=True)
        if action=='uninstall':q.add_argument('--id',required=True)
        if action=='rollback':q.add_argument('--backup',required=True)
        if action in ('install','uninstall','check'):q.add_argument('--legacy-profile')
    q=sub.add_parser('convert');q.add_argument('--profile',required=True);q.add_argument('--patch',required=True);q.add_argument('--derived',required=True);q.add_argument('--project',required=True);q.add_argument('--keys',required=True);q.add_argument('--output',required=True)
    return p
def main(argv=None):
    a=parser().parse_args(argv)
    if a.action=='convert':
        from conversion import convert
        result=convert(a)
    elif a.action=='inspect-game':result=dict(baseIdentity=base_identity(a.game))
    elif a.action=='install':result=install(a.mod,a.game,a.legacy_profile)
    elif a.action=='uninstall':result=uninstall(a.game,a.id,a.legacy_profile)
    elif a.action=='rollback':result=rollback(a.game,a.backup)
    else:result=dict(valid=True,receipt=verify_mod(a.mod,a.game,a.legacy_profile))
    print(json.dumps(result,ensure_ascii=False));return 0
if __name__=='__main__':
    try:sys.exit(main())
    except Exception as error:print(json.dumps(dict(ok=False,error=str(error)),ensure_ascii=False),file=sys.stderr);sys.exit(1)
