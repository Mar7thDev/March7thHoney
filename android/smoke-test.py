#!/usr/bin/env python3
"""Run the Android app on the connected device or emulator, the way a user does.

Installs the APK, starts the server with the button, waits for its web port, creates an account through the console,
leaves the app, stops the server and starts it again to find the account in the database. Expects an English
device. Screenshots and logs go to the report folder.
"""
import argparse
import re
import subprocess
import sys
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ElementTree
from pathlib import Path

PACKAGE = 'com.mar7thdev.march7thhoney'
PORT = 21000
CREATE_ACCOUNT = 'account create smoke smoke@example.com Passw0rd-1'


def adb(*arguments, check=True):
    return subprocess.run(['adb', *arguments], check=check, stdout=subprocess.PIPE, timeout=180).stdout


def shell(command, check=True):
    return adb('shell', command, check=check).decode('utf-8', 'replace')


def tap_node(node):
    left, top, right, bottom = map(int, re.findall(r'\d+', node.get('bounds')))
    shell(f'input tap {(left + right) // 2} {(top + bottom) // 2}')


class Screen:
    """The visible controls, found by resource ID or text."""

    def __init__(self):
        self.nodes = []
        for _ in range(10):
            # Refused while the screen keeps changing, as it does during the server's start.
            if 'dumped' in shell('uiautomator dump /sdcard/screen.xml 2>&1', check=False):
                tree = ElementTree.fromstring(adb('exec-out', 'cat', '/sdcard/screen.xml').decode('utf-8'))
                self.nodes = list(tree.iter('node'))
                dialog = [node for node in self.nodes if node.get('resource-id') == 'android:id/aerr_close']
                if not dialog:
                    return
                # Another app, usually the emulator's own launcher, hangs and its dialog covers this one.
                tap_node(dialog[0])
            time.sleep(1)
        raise RuntimeError('uiautomator could not read the screen')

    def find(self, name):
        for node in self.nodes:
            if node.get('resource-id') == f'{PACKAGE}:id/{name}':
                return node
        raise RuntimeError(f'{name} is not on the screen')

    def contains(self, text):
        return any(text in node.get('text', '') for node in self.nodes)


def tap(name):
    # A slow emulator can report the activity as started before it is on the screen.
    for attempt in range(20):
        try:
            node = Screen().find(name)
            break
        except RuntimeError:
            if attempt == 19:
                raise
            time.sleep(1)
    tap_node(node)


def wait_for(description, condition, timeout):
    started = time.monotonic()
    while not condition():
        if time.monotonic() - started > timeout:
            raise RuntimeError(f'timed out after {timeout} s: {description}')
        time.sleep(1)
    print(f'{time.monotonic() - started:6.1f} s  {description}', flush=True)


def get(path):
    with urllib.request.urlopen(f'http://127.0.0.1:{PORT}{path}', timeout=20) as response:
        return response.read().decode('utf-8', 'replace')


def status():
    return Screen().find('status').get('text')


def web_server_answers():
    if status() == 'Stopped':
        raise RuntimeError('the server exited during its start')
    try:
        return '<html' in get('/admin/index.html')
    except (urllib.error.URLError, ConnectionError, TimeoutError):
        return False


def start_server():
    tap('toggle')
    wait_for('the app starts the server', lambda: status() != 'Stopped', 30)
    wait_for('the web server answers', web_server_answers, 300)
    wait_for('the app shows Running', lambda: status() == 'Running', 30)


def stop_server():
    tap('toggle')
    wait_for('the app shows Stopped', lambda: status() == 'Stopped', 60)
    if not Screen().contains('exited with code 0'):
        raise RuntimeError('the server did not shut down cleanly')


def send_command(command, expected):
    tap('command')
    shell("input text '" + command.replace(' ', '%s') + "'")
    tap('send')
    wait_for(f'the console shows "{expected}"', lambda: Screen().contains(expected), 60)


def open_app():
    shell(f'am start -W -n {PACKAGE}/.MainActivity')


def exercise(report, apk):
    def screenshot(name):
        (report / f'{name}.png').write_bytes(adb('exec-out', 'screencap', '-p'))

    adb('install', '-r', '-g', str(apk))
    adb('forward', f'tcp:{PORT}', f'tcp:{PORT}')
    open_app()
    screenshot('1-installed')

    start_server()
    screenshot('2-running')
    get('/query_dispatch?version=smoke')
    send_command(CREATE_ACCOUNT, 'created successfully')
    shell('input keyevent KEYCODE_BACK')  # closes the keyboard
    screenshot('3-command')
    print(shell("ps -A -o RSS,NAME,ARGS | grep libmarch7th | grep -v grep", check=False).strip(), flush=True)

    shell('input keyevent KEYCODE_HOME')
    time.sleep(15)
    get('/admin/index.html')
    print('          the web server answers while the app is in the background', flush=True)

    open_app()
    stop_server()
    screenshot('4-stopped')

    tap('files')
    wait_for('the file manager lists the server folder', lambda: Screen().contains('Config.json'), 30)
    screenshot('5-files')
    open_app()

    start_server()
    send_command(CREATE_ACCOUNT, 'already exists')
    shell('input keyevent KEYCODE_BACK')
    stop_server()


def collect(report):
    """Keeps what explains a failure; only an emulator image without Google Play allows adb root."""
    try:
        (report / 'end.png').write_bytes(adb('exec-out', 'screencap', '-p', check=False))
        (report / 'logcat.txt').write_bytes(adb('logcat', '-d', check=False))
        adb('root', check=False)
        adb('wait-for-device')
        logs = f'/data/data/{PACKAGE}/files/server/Config'
        (report / 'server-logs.tar').write_bytes(adb('exec-out', 'tar', '-C', logs, '-cf', '-', 'Logs', check=False))
    except (subprocess.SubprocessError, OSError) as error:
        print(f'could not collect the report: {error}', file=sys.stderr)


def main():
    parser = argparse.ArgumentParser(description='Run the Android app on the connected device.')
    parser.add_argument('apk', type=Path)
    parser.add_argument('--report', type=Path, default=Path('report'))
    options = parser.parse_args()
    options.report.mkdir(parents=True, exist_ok=True)
    try:
        exercise(options.report, options.apk)
    finally:
        collect(options.report)
    print('Android smoke test passed')


if __name__ == '__main__':
    main()
