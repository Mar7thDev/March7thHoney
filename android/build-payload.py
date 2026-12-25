#!/usr/bin/env python3
"""Assemble what the Android app carries for one ABI, below android/payload/<abi>/.

- jniLibs/<abi>/libmarch7th.so: the launcher, the only file Android executes.
- assets/payload.zip: the .NET runtime (dotnet/), the published server (app/), time zone data (zoneinfo/) and the
  defaults for the server's working directory (server/).

The server is the ordinary net10.0 build. .NET 10 has no CoreCLR for Android's C library (bionic), so the app
carries the .NET 11 runtime that does and lets the server roll forward to it. ASP.NET Core is not published for
bionic, but its Linux package is managed code only. OpenSSL, which .NET on Linux expects from the system, is built
from source because Android does not offer its own copy to apps.

Needs Linux, the .NET SDK, an Android NDK (ANDROID_NDK_HOME), make and perl. Downloads are pinned by hash and kept
in android/.cache together with the OpenSSL build.
"""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys
import tarfile
import urllib.request
import zipfile
from pathlib import Path

ANDROID = Path(__file__).resolve().parent
REPOSITORY = ANDROID.parent
CACHE = ANDROID / '.cache'

MIN_API = 29  # minSdk in build.gradle
RUNTIME_VERSION = '11.0.1'
OPENSSL_VERSION = '3.5.10'
OPENSSL_SHA256 = '809c73022dfbda5dc7c6c6908cb838d59cbbace61c02f4e6b5cbf0b3c456ca03'

ABIS = {
    'arm64-v8a': {
        'arch': 'arm64',
        'triple': 'aarch64-linux-android',
        'openssl': 'android-arm64',
        'netcore': '16e2df949a58f28d5a30702eba09cced4dc1f668502fb18e0cdb2d7d86991206',
        'aspnetcore': '5b4e2d0869c67d9d72d2e6be8e7d9ed74c6803dff975fa1c01223e38a57a2edd',
    },
    'x86_64': {
        'arch': 'x64',
        'triple': 'x86_64-linux-android',
        'openssl': 'android-x86_64',
        'netcore': 'aaa8ffd2d457750b30b8b8980ce08d0935f223fb58ac3ffd4b4f18f3b541f21b',
        'aspnetcore': '4e2800857ccc221b52f41c4d203ed27871084c8b4ea3e320abb4af20b366089c',
    },
}

# Native files of the runtime package that a running server never loads: static libraries and the debugger.
UNUSED_NATIVE = ('.a', 'libmscordaccore.so', 'libmscordbi.so')


def run(*command, **options):
    print('+', ' '.join(str(part) for part in command), flush=True)
    subprocess.run([str(part) for part in command], check=True, **options)


def download(url, sha256):
    target = CACHE / url.rsplit('/', 1)[1]
    if not target.is_file():
        print('+ download', url, flush=True)
        CACHE.mkdir(parents=True, exist_ok=True)
        partial = target.with_suffix(target.suffix + '.partial')
        with urllib.request.urlopen(url, timeout=120) as response, partial.open('wb') as out:
            shutil.copyfileobj(response, out)
        partial.replace(target)
    actual = hashlib.sha256(target.read_bytes()).hexdigest()
    if actual != sha256:
        target.unlink()
        sys.exit(f'{url}: expected SHA-256 {sha256}, got {actual}')
    return target


def runtime_pack(name, sha256):
    name = name.lower()
    return download('https://api.nuget.org/v3-flatcontainer/'
                    f'{name}/{RUNTIME_VERSION}/{name}.{RUNTIME_VERSION}.nupkg', sha256)


def toolchain():
    ndk = os.environ.get('ANDROID_NDK_HOME') or os.environ.get('ANDROID_NDK_ROOT')
    if not ndk:
        sys.exit('ANDROID_NDK_HOME is not set')
    binaries = Path(ndk) / 'toolchains/llvm/prebuilt/linux-x86_64/bin'
    if not binaries.is_dir():
        sys.exit(f'{binaries} does not exist')
    return Path(ndk), binaries


def compiler(abi):
    return toolchain()[1] / f'{ABIS[abi]["triple"]}{MIN_API}-clang'


def unpack_framework(package, name, destination):
    """Lays a runtime package out as an installed shared framework and returns that folder."""
    folder = destination / 'shared' / name / RUNTIME_VERSION
    folder.mkdir(parents=True)
    with zipfile.ZipFile(package) as archive:
        for entry in archive.namelist():
            parts = entry.split('/')
            is_library = parts[0] == 'runtimes' and (parts[2] == 'native' and len(parts) == 4
                                                     or parts[2] == 'lib' and len(parts) == 5)
            if is_library and parts[-1] and not parts[-1].endswith(UNUSED_NATIVE):
                (folder / parts[-1]).write_bytes(archive.read(entry))
            elif len(parts) == 1 and parts[0].lower() in ('license.txt', 'third-party-notices.txt'):
                licenses = destination / 'licenses' / name
                licenses.mkdir(parents=True, exist_ok=True)
                (licenses / parts[0]).write_bytes(archive.read(entry))

    # The host refuses to start when a file on this list is missing.
    manifest = folder / f'{name}.deps.json'
    content = json.loads(manifest.read_text(encoding='utf-8'))
    for target in content['targets'].values():
        for library in target.values():
            for unused in [file for file in library.get('native', {}) if file.endswith(UNUSED_NATIVE)]:
                del library['native'][unused]
    manifest.write_text(json.dumps(content, indent=2), encoding='utf-8')
    return folder


def build_openssl(abi):
    """Builds libssl and libcrypto as the single library that .NET looks for."""
    library = CACHE / f'openssl-{OPENSSL_VERSION}-{abi}' / 'libssl.so.3'
    if library.is_file():
        return library
    source = download('https://github.com/openssl/openssl/releases/download/'
                      f'openssl-{OPENSSL_VERSION}/openssl-{OPENSSL_VERSION}.tar.gz', OPENSSL_SHA256)
    build = CACHE / f'build-{abi}'
    shutil.rmtree(build, ignore_errors=True)
    build.mkdir()
    with tarfile.open(source) as archive:
        archive.extractall(build, filter='data')
    tree = build / f'openssl-{OPENSSL_VERSION}'

    ndk, binaries = toolchain()
    environment = dict(os.environ, ANDROID_NDK_ROOT=str(ndk), PATH=f'{binaries}{os.pathsep}{os.environ["PATH"]}')
    run('./Configure', ABIS[abi]['openssl'], f'-D__ANDROID_API__={MIN_API}', '-fPIC', 'no-shared', 'no-module',
        'no-tests', cwd=tree, env=environment)
    run('make', f'-j{os.cpu_count()}', '-s', 'build_libs', cwd=tree, env=environment)

    # .NET opens libssl.so.3 and resolves every symbol through it. One library with that name also cannot be
    # confused with the libcrypto.so of the system.
    library.parent.mkdir(parents=True, exist_ok=True)
    partial = library.with_name('partial.so')
    run(compiler(abi), '-shared', '-s', '-o', partial, '-Wl,-soname,libssl.so.3', '-Wl,-Bsymbolic',
        '-Wl,-z,max-page-size=16384', '-Wl,--whole-archive', tree / 'libssl.a', tree / 'libcrypto.a',
        '-Wl,--no-whole-archive', '-ldl')
    shutil.copy(tree / 'LICENSE.txt', library.parent / 'LICENSE.txt')
    partial.replace(library)
    shutil.rmtree(build)
    return library


def copy_zoneinfo(destination):
    source = Path('/usr/share/zoneinfo')
    if not (source / 'Asia/Shanghai').is_file():
        sys.exit(f'{source} has no time zone data; install the tzdata package')
    # posix/ and right/ repeat every zone.
    shutil.copytree(source, destination, ignore=lambda folder, names: [
        name for name in names if Path(folder) == source and name in ('posix', 'right', 'localtime', 'posixrules')])


def write_archive(content, archive):
    archive.parent.mkdir(parents=True)
    with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as out:
        for file in sorted(content.rglob('*')):
            if file.is_file():
                out.write(file, file.relative_to(content).as_posix())
    print(f'{archive.relative_to(REPOSITORY)}: {archive.stat().st_size / 2**20:.1f} MB')


def main():
    parser = argparse.ArgumentParser(description='Assemble the server and its runtime for the Android app.')
    parser.add_argument('--abi', choices=ABIS, default='arm64-v8a')
    parser.add_argument('--resource', type=Path, help='the Resource.bin to include')
    options = parser.parse_args()
    abi = ABIS[options.abi]
    if options.resource and not options.resource.is_file():
        sys.exit(f'{options.resource} does not exist')

    output = ANDROID / 'payload' / options.abi
    shutil.rmtree(output, ignore_errors=True)
    content = output / 'content'

    # The android RID selects SQLite's Android library; the stock host cannot run on Android anyway. Event tracing is
    # off because the bionic runtime 11.0.1 crashes when it starts it: its core library calls a native function that
    # libcoreclr.so does not have there.
    run('dotnet', 'publish', REPOSITORY / 'Program/Program.csproj', '-c', 'Release', '-r', f'android-{abi["arch"]}',
        '--self-contained', 'false', '-p:UseAppHost=false', '-p:EventSourceSupport=false', '-o', content / 'app')
    (content / 'server').mkdir()
    (content / 'app/Config').rename(content / 'server/Config')
    if options.resource:
        shutil.copy(options.resource, content / 'server/Config/Resource.bin')

    dotnet = content / 'dotnet'
    core = unpack_framework(runtime_pack(f'Microsoft.NETCore.App.Runtime.linux-bionic-{abi["arch"]}', abi['netcore']),
                            'Microsoft.NETCore.App', dotnet)
    unpack_framework(runtime_pack(f'Microsoft.AspNetCore.App.Runtime.linux-{abi["arch"]}', abi['aspnetcore']),
                     'Microsoft.AspNetCore.App', dotnet)
    (core / 'libhostfxr.so').rename(dotnet / 'libhostfxr.so')

    openssl = build_openssl(options.abi)
    (dotnet / 'lib').mkdir()
    shutil.copy(openssl, dotnet / 'lib')
    (dotnet / 'licenses/OpenSSL').mkdir()
    shutil.copy(openssl.with_name('LICENSE.txt'), dotnet / 'licenses/OpenSSL')

    copy_zoneinfo(content / 'zoneinfo')
    write_archive(content, output / 'assets/payload.zip')
    shutil.rmtree(content)

    launcher = output / 'jniLibs' / options.abi / 'libmarch7th.so'
    launcher.parent.mkdir(parents=True)
    run(compiler(options.abi), '-O2', '-Wall', '-Werror', '-s', '-Wl,-z,max-page-size=16384', '-o', launcher,
        ANDROID / 'launcher/launcher.c', '-ldl')


if __name__ == '__main__':
    main()
