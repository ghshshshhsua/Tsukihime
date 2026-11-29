"""Build and verify the authenticated encrypted TSUKIPK2 resource container."""
import argparse
import base64
import hmac
import io
from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes
from cryptography.hazmat.primitives import padding
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import struct
import tempfile

MAGIC = b'TSUKIPK2'
HEADER = struct.Struct('<8sqqi16s32s')
HEADER_PREFIX = struct.Struct('<8sqqi16s')
CHUNK = 8 * 1024 * 1024


def key_safe(key):
    if not isinstance(key, str) or not key or '\\' in key or ':' in key or '\0' in key:
        raise ValueError(f'Unsafe key: {key!r}')
    if key.startswith('/') or any(p in ('', '.', '..') for p in key.split('/')):
        raise ValueError(f'Unsafe key: {key!r}')
    return key


def hash_file(path):
    h = hashlib.sha256()
    with open(path, 'rb') as stream:
        for block in iter(lambda: stream.read(CHUNK), b''):
            h.update(block)
    return h.hexdigest()


def load_keys(path):
    data = json.loads(Path(path).read_text(encoding='utf-8-sig'))
    keys = tuple(base64.b64decode(data[name], validate=True) for name in ('encryption', 'authentication'))
    if any(len(key) != 32 for key in keys) or keys[0] == keys[1]:
        raise ValueError('Resource keys must be independent 256-bit keys')
    return keys


def aes_encrypt(data, key, iv):
    padder = padding.PKCS7(128).padder()
    encryptor = Cipher(algorithms.AES(key), modes.CBC(iv)).encryptor()
    return encryptor.update(padder.update(data) + padder.finalize()) + encryptor.finalize()


def aes_decrypt(data, key, iv):
    decryptor = Cipher(algorithms.AES(key), modes.CBC(iv)).decryptor()
    unpadder = padding.PKCS7(128).unpadder()
    return unpadder.update(decryptor.update(data) + decryptor.finalize()) + unpadder.finalize()


def write_pack(entries, target, keys):
    encryption_key, auth_key = keys
    target = Path(target)
    if target.exists():
        raise FileExistsError(target)
    target.parent.mkdir(parents=True, exist_ok=True)
    partial = target.with_name(target.name + '.partial')
    rows, seen = [], set()
    with partial.open('xb') as out:
        out.write(bytes(HEADER.size))
        for number, (key, source) in enumerate(entries, 1):
            key_safe(key)
            if key.lower() in seen:
                raise ValueError('Duplicate key: ' + key)
            seen.add(key.lower())
            start, digest, length = out.tell(), hashlib.sha256(), 0
            iv = os.urandom(16)
            auth = hmac.new(auth_key, b'entry' + iv, hashlib.sha256)
            encryptor = Cipher(algorithms.AES(encryption_key), modes.CBC(iv)).encryptor()
            padder = padding.PKCS7(128).padder()
            before = source.stat()
            with source.open('rb') as inp:
                for block in iter(lambda: inp.read(CHUNK), b''):
                    length += len(block)
                    digest.update(block)
                    encrypted = encryptor.update(padder.update(block))
                    out.write(encrypted)
                    auth.update(encrypted)
            encrypted = encryptor.update(padder.finalize()) + encryptor.finalize()
            out.write(encrypted)
            auth.update(encrypted)
            after = source.stat()
            cipher_length = out.tell() - start
            if length != before.st_size or before.st_size != after.st_size or before.st_mtime_ns != after.st_mtime_ns:
                raise ValueError('Source changed during packing: ' + str(source))
            rows.append(dict(path=key, offset=start, length=length, cipherLength=cipher_length,
                             iv=iv.hex(), sha256=digest.hexdigest(), hmac=auth.hexdigest()))
            if number % 2000 == 0:
                print(f'Encrypted {number}/{len(entries)} entries', flush=True)
        index_offset = out.tell()
        index = io.BytesIO()
        for row in rows:
            encoded = row['path'].encode('utf-8')
            index.write(struct.pack('<i', len(encoded)))
            index.write(encoded)
            index.write(struct.pack('<qqq', row['offset'], row['length'], row['cipherLength']))
            index.write(bytes.fromhex(row['iv']))
            index.write(bytes.fromhex(row['sha256']))
            index.write(bytes.fromhex(row['hmac']))
        index_iv = os.urandom(16)
        cipher_index = aes_encrypt(index.getvalue(), encryption_key, index_iv)
        prefix = HEADER_PREFIX.pack(MAGIC, index_offset, len(cipher_index), len(rows), index_iv)
        index_auth = hmac.new(auth_key, b'index' + prefix + cipher_index, hashlib.sha256).digest()
        out.write(cipher_index)
        out.seek(0)
        out.write(prefix + index_auth)
        out.flush()
        os.fsync(out.fileno())
    verified = verify_pack(partial, keys)
    if verified != rows:
        raise ValueError('Read-back index differs from written index')
    partial.replace(target)
    return rows


def read_exact(stream, length):
    data = stream.read(length)
    if len(data) != length:
        raise ValueError('Truncated package')
    return data


def verify_pack(path, keys):
    encryption_key, auth_key = keys
    rows, seen = [], set()
    with Path(path).open('rb') as stream:
        size = os.fstat(stream.fileno()).st_size
        header = read_exact(stream, HEADER.size)
        magic, index_offset, index_length, count, index_iv, index_hmac = HEADER.unpack(header)
        if (magic != MAGIC or index_offset < HEADER.size or index_length <= 0 or index_length % 16
                or index_length > 256 * 1024 * 1024 or index_offset + index_length != size
                or count < 0 or count > index_length // 109):
            raise ValueError('Invalid package header')
        stream.seek(index_offset)
        cipher_index = read_exact(stream, index_length)
        expected_hmac = hmac.new(auth_key, b'index' + header[:44] + cipher_index, hashlib.sha256).digest()
        if not hmac.compare_digest(expected_hmac, index_hmac):
            raise ValueError('Index authentication failed')
        plaintext_index = aes_decrypt(cipher_index, encryption_key, index_iv)
        index = io.BytesIO(plaintext_index)
        expected_offset = HEADER.size
        for _ in range(count):
            length, = struct.unpack('<i', read_exact(index, 4))
            if length < 1 or length > 32768:
                raise ValueError('Invalid path length')
            key = key_safe(read_exact(index, length).decode('utf-8', errors='strict'))
            offset, size_entry, cipher_length = struct.unpack('<qqq', read_exact(index, 24))
            iv = read_exact(index, 16)
            digest = read_exact(index, 32).hex()
            entry_hmac = read_exact(index, 32).hex()
            if (key.lower() in seen or offset != expected_offset or size_entry < 0
                    or cipher_length != (size_entry // 16 + 1) * 16 or offset + cipher_length > index_offset):
                raise ValueError('Invalid/duplicate/overlapping entry')
            seen.add(key.lower())
            expected_offset += cipher_length
            rows.append(dict(path=key, offset=offset, length=size_entry, cipherLength=cipher_length,
                             iv=iv.hex(), sha256=digest, hmac=entry_hmac))
        if index.tell() != len(plaintext_index) or expected_offset != index_offset:
            raise ValueError('Unindexed bytes or trailing data')
        for number, row in enumerate(rows, 1):
            stream.seek(row['offset'])
            remaining, digest, length = row['cipherLength'], hashlib.sha256(), 0
            iv = bytes.fromhex(row['iv'])
            auth = hmac.new(auth_key, b'entry' + iv, hashlib.sha256)
            decryptor = Cipher(algorithms.AES(encryption_key), modes.CBC(iv)).decryptor()
            unpadder = padding.PKCS7(128).unpadder()
            # Verification does not expose plaintext: hash decrypted chunks, then require both authentication and SHA256.
            while remaining:
                block = read_exact(stream, min(CHUNK, remaining))
                auth.update(block)
                decoded = unpadder.update(decryptor.update(block))
                digest.update(decoded)
                length += len(decoded)
                remaining -= len(block)
            if not hmac.compare_digest(auth.hexdigest(), row['hmac']):
                raise ValueError('Payload authentication failed: ' + row['path'])
            decoded = unpadder.update(decryptor.finalize()) + unpadder.finalize()
            digest.update(decoded)
            length += len(decoded)
            if length != row['length'] or digest.hexdigest() != row['sha256']:
                raise ValueError('Decrypted payload SHA256 mismatch: ' + row['path'])
            if number % 4000 == 0:
                print(f'Authenticated and decrypted {number}/{len(rows)} payloads', flush=True)
    return rows


def source_inside(root, relative):
    key_safe(relative)
    path = (root / relative).resolve()
    if not path.is_relative_to(root.resolve()) or not path.is_file():
        raise ValueError('Missing or escaping source: ' + relative)
    return path


def plan(project, build):
    content = project / 'ExternalContent/FullStory'
    chapter = content / 'chapter.json'
    document = json.loads(chapter.read_text(encoding='utf-8-sig'))
    if not document.get('scenes') or not document.get('media'):
        raise ValueError('Empty story resource table')
    entries = {'Content/chapter.json': chapter}
    for item in document['media']:
        relative = item['path'].replace('\\', '/')
        if not relative.startswith('media/'):
            raise ValueError('Unexpected story media path')
        key = 'Content/' + relative
        source = source_inside(content, relative)
        if key in entries and entries[key] != source:
            raise ValueError('Conflicting media key')
        entries[key] = source
    support = build / 'Tsukihime_Data/StreamingAssets'
    if not support.is_dir():
        raise FileNotFoundError(support)
    for source in support.rglob('*'):
        if not source.is_file():
            continue
        relative = source.relative_to(support).as_posix()
        if relative.startswith('Chapter01/') or source.suffix.lower() == '.meta' or relative == 'PortUI/StartupNotice.txt':
            continue
        if source.name in ('game.pak', 'game.pak.partial'):
            continue
        entries['Support/' + key_safe(relative)] = source_inside(support, relative)
    folded = [key.lower() for key in entries]
    if len(set(folded)) != len(folded):
        raise ValueError('Case-insensitive duplicate keys')
    rows = sorted(entries.items())
    return rows, len(document['scenes']), len(document['media'])


def copy_verified(source, target, records, relative):
    target.parent.mkdir(parents=True, exist_ok=True)
    before = hash_file(source)
    shutil.copyfile(source, target)
    if hash_file(target) != before:
        raise ValueError('Copy verification failed: ' + str(source))
    records.append(dict(path=relative, bytes=target.stat().st_size, sha256=before))


def package(args):
    project, build, destination, report = map(lambda p: Path(p).resolve(), (args.project, args.build, args.output, args.report))
    if report == destination or report.is_relative_to(destination):
        raise ValueError('Reports must be outside product directory')
    required = ('Tsukihime.exe', 'UnityPlayer.dll', 'Tsukihime_Data/Managed/Assembly-CSharp.dll', '月姫.exe', 'ゲーム設定.exe')
    for name in required:
        if not (build / name).is_file():
            raise FileNotFoundError(build / name)
    keys = load_keys(args.keys or project / 'Tools/resource-pack-keys.json')
    entries, scenes, media = plan(project, build)
    summary = dict(format='TSUKIPK2', destination=str(destination), entries=len(entries), scenes=scenes, mediaRecords=media,
                   payloadBytes=sum(p.stat().st_size for _, p in entries), encryption=True, zip=False)
    report.mkdir(parents=True, exist_ok=True)
    (report / 'plan.json').write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding='utf-8')
    (report / 'source-plan.json').write_text(json.dumps([dict(path=k, source=str(p), bytes=p.stat().st_size) for k, p in entries], ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(summary, ensure_ascii=False), flush=True)
    if args.plan:
        return
    if destination.exists():
        raise FileExistsError('Use a new destination; existing releases are never overwritten: ' + str(destination))
    destination.parent.mkdir(parents=True, exist_ok=True)
    if shutil.disk_usage(destination.parent).free < summary['payloadBytes'] * 1.12 + 1024**3:
        raise ValueError('Insufficient destination disk space')
    destination.mkdir()
    rows = write_pack(entries, destination / 'Runtime/Tsukihime_Data/StreamingAssets/game.pak', keys)
    (report / 'pak-index-sha256.json').write_text(json.dumps(rows, ensure_ascii=False, indent=2), encoding='utf-8')
    manifest = []
    for source in sorted(build.rglob('*')):
        if not source.is_file():
            continue
        relative = source.relative_to(build).as_posix()
        if relative in ('月姫.exe', 'ゲーム設定.exe'):
            copy_verified(source, destination / relative, manifest, relative)
            continue
        if relative.startswith('Tsukihime_Data/StreamingAssets/') or any(s in relative for s in ('BackUpThisFolder', 'BurstDebugInformation')):
            continue
        if source.suffix.lower() in ('.pdb', '.mdb', '.log', '.dmp', '.cmd', '.bat') or source.name in ('Moonlit-Content.txt', 'Moonlit.Launcher.json'):
            continue
        if not (relative.startswith(('Tsukihime_Data/', 'MonoBleedingEdge/')) or relative in ('Tsukihime.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe')):
            continue
        copy_verified(source, destination / 'Runtime' / relative, manifest, 'Runtime/' + relative)
    decoder = project / 'ExternalContent/FullStory/tools/vgmstream'
    if not (decoder / 'vgmstream-cli.exe').is_file():
        raise FileNotFoundError('Missing audio decoder')
    for source in sorted(decoder.iterdir()):
        if source.is_file() and (source.name in ('vgmstream-cli.exe', 'COPYING', 'README.md', 'USAGE.md') or source.suffix.lower() == '.dll'):
            relative = 'Runtime/Decoder/' + source.name
            copy_verified(source, destination / relative, manifest, relative)
    readme = '月姫 -A piece of blue glass moon-\n\n双击「月姫.exe」开始游戏。双击「ゲーム設定.exe」调整分辨率及显示模式。\n保留 Runtime 文件夹。无需 Unity 编辑器。\n本程序为个人 PC 移植，游戏内容为日文。\n'
    (destination / 'お読みください.txt').write_text(readme, encoding='utf-8-sig')
    manifest.append(dict(path='お読みください.txt', bytes=(destination/'お読みください.txt').stat().st_size, sha256=hash_file(destination/'お読みください.txt')))
    pak = destination / 'Runtime/Tsukihime_Data/StreamingAssets/game.pak'
    manifest.append(dict(path=pak.relative_to(destination).as_posix(), bytes=pak.stat().st_size, sha256=hash_file(pak)))
    (report / 'files-sha256.json').write_text(json.dumps(sorted(manifest, key=lambda r:r['path']), ensure_ascii=False, indent=2), encoding='utf-8')
    summary.update(completed=True, payloadHashesVerified=len(rows), files=len(manifest), totalBytes=sum(r['bytes'] for r in manifest))
    (report / 'result.json').write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(summary, ensure_ascii=False), flush=True)


def self_test():
    checks = 0
    with tempfile.TemporaryDirectory(prefix='tsukipk-fixture-') as temp:
        root = Path(temp)
        a, b = root/'a', root/'b'
        a.write_bytes(b'\x00\xfforiginal\x00payload')
        b.write_bytes(b'')
        keys = (os.urandom(32), os.urandom(32))
        rows = write_pack([('Content/media/日本語.png', a), ('Support/empty.json', b)], root/'fixture.pak', keys)
        assert len(rows) == 2 and rows[0]['offset'] == 76 and rows[1]['length'] == 0
        checks += 1
        data = (root/'fixture.pak').read_bytes()
        for mutated in (data[:76] + bytes([data[76] ^ 1]) + data[77:], data[:-1] + bytes([data[-1] ^ 1]), data[:-1], data+b'junk', b'BADMAGIC'+data[8:]):
            (root/'bad.pak').write_bytes(mutated)
            try:
                verify_pack(root/'bad.pak', keys)
            except ValueError:
                checks += 1
            else:
                raise AssertionError('Corrupt fixture accepted')
        for key in ('../x', '/absolute', 'C:/x', 'Content//x', 'Content/./x', 'Content/../x', 'Content\\x', 'Content/\0x'):
            try:
                key_safe(key)
            except ValueError:
                checks += 1
            else:
                raise AssertionError('Unsafe key accepted')
        try:
            write_pack([('Support/A', a), ('support/a', b)], root/'duplicate.pak', keys)
        except ValueError:
            checks += 1
        else:
            raise AssertionError('Duplicate accepted')
        try:
            source_inside(root, '../outside')
        except ValueError:
            checks += 1
        else:
            raise AssertionError('Path escape accepted')
        for wrong_keys in ((os.urandom(32), keys[1]), (keys[0], os.urandom(32))):
            try:
                verify_pack(root/'fixture.pak', wrong_keys)
            except ValueError:
                checks += 1
            else:
                raise AssertionError('Wrong key accepted')
        assert b'original' not in data and 'Content/media/'.encode() not in data
        checks += 1
    print(json.dumps(dict(selfTest='passed', checks=checks)))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--self-test', action='store_true')
    parser.add_argument('--verify')
    parser.add_argument('--keys')
    parser.add_argument('--project')
    parser.add_argument('--build')
    parser.add_argument('--output')
    parser.add_argument('--report')
    parser.add_argument('--plan', action='store_true')
    args = parser.parse_args()
    if args.self_test:
        self_test()
    elif args.verify:
        print(json.dumps(dict(verifiedEntries=len(verify_pack(args.verify, load_keys(args.keys or Path(__file__).with_name('resource-pack-keys.json')))))))
    elif all((args.project, args.build, args.output, args.report)):
        package(args)
    else:
        parser.error('Provide project/build/output/report, or --verify, or --self-test')
