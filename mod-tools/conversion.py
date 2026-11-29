"""Explicit local adaptation profiles. No bundled assets, SDK, fonts or keys."""
from pathlib import Path
import contextlib, importlib.util, json, struct, sys, tempfile, os
from mod_tool import read, write, sha, require, digest, root, child, relative, cleanup, manifest, check_identity, verify_mod, RECEIPT

def source_file(record, roots):
    require(isinstance(record,dict) and record.get('root','derived') in roots, 'Unknown resource root')
    path=child(roots[record.get('root','derived')],record['path'])
    require(path.is_file() and digest(record.get('sha256')) and sha(path)==record['sha256'].lower(), 'Resource/source hash mismatch: '+record['path'])
    return path

def scr_strings(path):
    """The CHS mrgd00 indexed UTF-8/CRLF table; not a generic archive decoder."""
    data=path.read_bytes();require(len(data)>=24 and data[:6]==b'mrgd00','Unsupported SCR header; an adapter is required')
    count=struct.unpack_from('<H',data,6)[0];base=8+8*count
    require(count>=2 and base<=len(data),'Invalid SCR header/table bounds')
    sections=[]
    for index in range(2):
        a,b,c,d=struct.unpack_from('<4H',data,8+8*index);offset=base+a*2048+b;length=((c-1)//32)*65536+d if c else d
        require(base<=offset<=len(data) and (index!=0 or offset+length<=len(data)),'Invalid SCR section bounds')
        sections.append((offset,length))
    table=data[sections[0][0]:sum(sections[0])];strings=data[sections[1][0]:]
    require(len(table)%4==0,'Invalid SCR index length');result=[]
    for offset, in struct.iter_unpack('>I',table):
        if offset==0xffffffff:break
        require(offset<=len(strings),'SCR string offset outside file')
        if offset==len(strings):result.append('');continue
        end=strings.find(b'\r\n',offset);require(end>=0,'SCR string lacks CRLF')
        result.append(strings[offset:end].decode('utf-8',errors='strict'))
    require(result,'Empty SCR text table');return result

def convert(args):
    profile_path=root(args.profile);p=read(profile_path)
    require(p.get('format')==1 and p.get('mode') in ('mapped','scr-mrg'),'Unsupported adaptation profile schema/mode')
    m=dict(p['mod']);m.setdefault('format',1);m.setdefault('enabled',True);fixed=manifest(m);check_identity(p['baseIdentity'])
    roots={name:root(getattr(args,name)) for name in ('patch','derived','project')}
    output=root(args.output);require(not output.exists(),'Output exists; preserve it and choose a new directory')
    # Read and check every declared version binding before creating output.
    for binding in p.get('derivedBindings',[]):source_file(binding,roots)
    entries=[];seen=set()
    def add(key,path):
        relative(key);require(key.startswith(('Content/','Support/')),'Resource outside supported namespaces')
        require(key.casefold() not in seen,'Duplicate/case-colliding resource key: '+key)
        seen.add(key.casefold());entries.append((key,path))
    for row in p.get('resources',[]):add(row['key'],source_file(row,roots))
    chapter_config=p.get('chapter');chapter=None;chapter_evidence=None
    if p['mode']=='scr-mrg':
        require(isinstance(chapter_config,dict),'scr-mrg requires chapter source/base mapping')
        source=source_file(chapter_config['source'],roots);base=source_file(chapter_config['base'],roots)
        require(sha(base)==m['baseChapterSha256'].lower(),'Base chapter mismatch')
        support=p.get('textSupport',{})
        require(support.get('forSourceSha256','').lower()==sha(source) and support.get('files'),'New SCR text requires explicitly source-bound font/layout support')
        support_paths={source_file(r,roots).resolve() for r in support['files']}
        require(support_paths.issubset({f.resolve() for _,f in entries}),'Font/layout support must be included in resource mappings')
        chapter=read(base);texts=scr_strings(source);ids=[r['id'] for r in chapter['lines']]
        require(len(ids)==len(set(ids)) and all(type(i) is int and 0<=i<len(texts) for i in ids),'SCR does not cover every base line')
        changed=0
        for line in chapter['lines']:
            changed+=line['ja']!=texts[line['id']];line['ja']=texts[line['id']]
        repairs=chapter_config.get('repairs',[])
        require(len({r['id'] for r in repairs})==len(repairs),'Duplicate explicit text repair')
        for repair in repairs:
            line=next((x for x in chapter['lines'] if x['id']==repair['id']),None)
            require(line is not None and line['ja']==repair['before'],'Explicit text repair precondition failed')
            line['ja']=repair['after']
        chapter_evidence=dict(sourceSha256=sha(source),baseChapterSha256=sha(base),sourceStrings=len(texts),usedLines=len(ids),changedLines=changed,explicitRepairs=len(repairs),commandsAndOtherFieldsPreserved=True)
    notices=[]
    for notice in p.get('notices',[]):
        name=notice['name'];key=relative(name)
        require(len(key.parts)==1 and key.suffix.lower() in ('.pdf','.txt','.md') and name not in (RECEIPT,'mod.json','mod.pak'),'Invalid notice filename')
        require(name.casefold() not in {n.casefold() for n,_ in notices},'Duplicate notice name')
        notices.append((name,source_file(notice,roots)))
    output.parent.mkdir(parents=True,exist_ok=True);work=Path(tempfile.mkdtemp(prefix='.mod-convert-',dir=output.parent))
    try:
        if chapter is not None:
            path=work/'chapter.json';path.write_text(json.dumps(chapter,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
            if chapter_config.get('outputSha256'):require(sha(path)==chapter_config['outputSha256'].lower(),'Converted chapter does not match adapted version')
            add(chapter_config.get('outputKey','Content/chapter.json'),path)
        require(entries and 'Content/chapter.json'.casefold() in seen,'Complete mapped chapter is required')
        require(all(relative(k) and k.casefold() in seen for k in p.get('requiredResources',[])),'Required adapted resources are missing')
        expected={key:sha(path) for key,path in entries}
        packer_path=child(roots['project'],'Tools/pack_product.py')
        require(packer_path.is_file(),'Local adaptation environment must provide Tools/pack_product.py')
        # The operator explicitly selects the trusted local project. Profiles
        # cannot specify or execute arbitrary Python/shell adapters.
        spec=importlib.util.spec_from_file_location('_local_mod_pack_writer',packer_path);packer=importlib.util.module_from_spec(spec);spec.loader.exec_module(packer)
        keys=packer.load_keys(root(args.keys));mod=work/'mod';mod.mkdir()
        with contextlib.redirect_stdout(sys.stderr):rows=packer.write_pack(sorted(entries),mod/'mod.pak',keys)
        require(len(rows)==len(entries) and {r['path']:r['sha256'].lower() for r in rows}==expected,'Authenticated pack read-back differs from input resources')
        write(mod/'mod.json',m)
        import shutil
        for name,path in notices:shutil.copyfile(path,mod/name)
        receipt=dict(format=2,mod=fixed,baseIdentity=p['baseIdentity'],profileSha256=sha(profile_path),resources=[dict(path=k,sha256=v) for k,v in sorted(expected.items())],files={f.name:sha(f) for f in mod.iterdir()},conversionMode=p['mode'],chapterConversion=chapter_evidence)
        write(mod/RECEIPT,receipt);verify_mod(mod)
        os.replace(mod,output)
        return dict(converted=True,id=m['id'],version=m['version'],resources=len(entries),output=str(output),chapterConversion=chapter_evidence)
    finally:cleanup(work,output.parent,'.mod-convert-')
