#!/usr/bin/env python3
"""Baseline-guarded Skill copy. Dry-run unless --apply. No Git/remote mutations.

内容同一性按「换行归一化后」的字节判定：源仓与副本所在仓库允许不同检出风格
（LF / CRLF），换行差异不算改动，也不会被当成冲突或污染内容哈希。
写回时保留目标原有的换行风格，避免整目录出现纯换行 diff。
"""
import argparse,hashlib,json,subprocess,sys
from pathlib import Path

TEXTISH={'.md','.py','.json','.yml','.yaml','.txt','.ps1','.html','.css','.js'}

def norm(b):
    return b.replace(b'\r\n',b'\n')

def tree(root):
    return {p.relative_to(root).as_posix():p.read_bytes() for p in root.rglob('*') if p.is_file() and not any(x in p.relative_to(root).parts for x in ['.git','__pycache__']) and p.name!='.sync-source.json'}

def run(root,*args):
    p=subprocess.run(['git','-C',str(root),*args],capture_output=True)
    return p.stdout if p.returncode==0 else None

def digest(files):
    return hashlib.sha256(json.dumps({k:hashlib.sha256(norm(v)).hexdigest() for k,v in sorted(files.items())},sort_keys=True).encode()).hexdigest()

def target_eol(target):
    """目标现有副本的主流换行风格；空目录回退 LF。"""
    crlf=lf=0
    for p in target.rglob('*'):
        if p.is_file() and p.suffix in TEXTISH and p.name!='.sync-source.json':
            head=p.read_bytes()[:8192]
            crlf+=head.count(b'\r\n');lf+=head.count(b'\n')-head.count(b'\r\n')
    return b'\r\n' if crlf>lf else b'\n'

def with_eol(data,eol):
    return norm(data) if eol==b'\n' else norm(data).replace(b'\n',b'\r\n')

def main():
    p=argparse.ArgumentParser();p.add_argument('--source',type=Path,required=True);p.add_argument('--target',type=Path,action='append',required=True);p.add_argument('--baseline-ref',default='HEAD');p.add_argument('--apply',action='store_true');a=p.parse_args();source=a.source.resolve();files=tree(source)
    if 'SKILL.md' not in files:raise SystemExit('Source SKILL.md missing')
    remote=(run(source,'remote','get-url','origin') or b'').decode().strip()
    baseline_names=run(source,'ls-tree','-r','--name-only',a.baseline_ref)
    if baseline_names is None:raise SystemExit('Baseline ref unavailable')
    baseline={name:run(source,'show',a.baseline_ref+':'+name) for name in baseline_names.decode().splitlines()}
    conflicts=[];targets=[]
    for raw in a.target:
        target=raw.resolve()
        if raw.is_symlink() or target==source or source in target.parents or target in source.parents:raise SystemExit('Unsafe target '+str(raw))
        repo_bytes=run(target if target.exists() else target.parent if target.parent.exists() else target.parent.parent,'rev-parse','--show-toplevel')
        repo=Path(repo_bytes.decode().strip()) if repo_bytes else None
        if target.exists() and any(p.is_symlink() for p in target.rglob('*')):raise SystemExit('Symlink inside target '+str(target))
        local=tree(target) if target.exists() else {}
        if repo:
            prefix=target.relative_to(repo).as_posix()+'/'
            tracked=(run(repo,'ls-tree','-r','--name-only','HEAD','--',prefix) or b'').decode().splitlines()
            for path in tracked:
                rel=path[len(prefix):]
                if rel=='.sync-source.json':continue
                if rel not in local:local[rel]=run(repo,'show','HEAD:'+path) or b''
        verified_previous=False
        marker=target/'.sync-source.json'
        if marker.is_file():
            try:
                recorded=json.loads(marker.read_text())
                verified_previous=(recorded.get('contentSha256')==digest(local) and recorded.get('sourceRemote')==remote)
            except (ValueError,OSError):pass
        for name,value in local.items():
            if name=='.sync-source.json':continue
            if name not in files or (not verified_previous and norm(value)!=norm(files[name]) and norm(value)!=norm(baseline.get(name) or b'')):
                conflicts.append({'target':str(target),'file':name,'kind':'target-only' if name not in files else 'locally-modified'})
        targets.append(target)
    if conflicts:
        print(json.dumps({'applied':False,'conflicts':conflicts},ensure_ascii=False,indent=2));return 2
    manifest={'sourceRemote':remote,'baselineCommit':(run(source,'rev-parse',a.baseline_ref) or b'').decode().strip(),'sourceState':'working-tree' if (run(source,'status','--porcelain') or b'').strip() else 'committed','sourceCommit':(run(source,'rev-parse','HEAD') or b'').decode().strip(),'contentSha256':digest(files)}
    if a.apply:
        for target in targets:
            default=target_eol(target) if target.exists() else b'\n'
            for name,data in files.items():
                out=target/name;out.parent.mkdir(parents=True,exist_ok=True)
                eol=default
                if out.is_file():eol=b'\r\n' if out.read_bytes().count(b'\r\n') else b'\n'
                out.write_bytes(with_eol(data,eol))
            (target/'.sync-source.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n')
    print(json.dumps({'applied':a.apply,'filesPerTarget':len(files),'targets':[str(x) for x in targets],'manifest':manifest,'conflicts':[]},ensure_ascii=False,indent=2));return 0

if __name__=='__main__':sys.exit(main())
