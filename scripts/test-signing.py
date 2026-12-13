"""Exercise the exact two workflow signers on Linux. Only ephemeral fixtures are used."""
import os
from pathlib import Path
import secrets
import subprocess
import tempfile
import textwrap

def signer(name):
    yaml = Path('.github/workflows/' + name + '.yml').read_text()
    return textwrap.dedent(yaml.split("python3 -I - <<'SIGNER'\n", 1)[1].split('\n          SIGNER', 1)[0])

source = signer('verify-signing')
if source != signer('release'):
    raise SystemExit('Signers have diverged')

def ssl(*args, data=None):
    return subprocess.run(['openssl', *args], input=data, stdout=subprocess.PIPE,
                          stderr=subprocess.DEVNULL, check=True).stdout

with tempfile.TemporaryDirectory() as tmp:
    os.chdir(tmp)
    password = b'  ' + secrets.token_hex(32).encode() + b'  '
    pem = ssl('genpkey', '-algorithm', 'ED25519', '-aes-256-cbc', '-pass', 'stdin', data=password+b'\n')
    def export(key):
        with tempfile.TemporaryFile() as f:
            f.write(key)
            f.flush()
            return subprocess.run(['openssl','pkey','-in',f'/proc/self/fd/{f.fileno()}',
                '-passin','stdin','-pubout','-outform','DER'], input=password+b'\n',
                pass_fds=(f.fileno(),), check=True, capture_output=True).stdout

    pub = export(pem)
    Path('message').write_bytes(b'MSL:ED25519:KEY-POSSESSION:TEST-ONLY:v1\n' + secrets.token_bytes(32))
    def run(label, expected, key=pem, pw=password, public=pub, script=source):
        Path('signature').unlink(missing_ok=True)
        Path('expected.der').write_bytes(public)
        result = subprocess.run(['python3','-I','-'], input=script.encode(), capture_output=True,
            env={'PATH':'/usr/bin:/bin', 'MSL_ED25519_PROD_KEY_PEM':key.decode(),
                 'MSL_ED25519_PROD_KEY_PASSPHRASE':pw.decode()}, timeout=30)
        output = result.stdout
        if result.stderr or any(s in output for s in [password.strip(), *pem.splitlines()]):
            raise SystemExit('Unexpected diagnostic output in ' + label)
        if b'PASS 09' not in output or (expected and (result.returncode != 1 or
                ('FAIL '+expected).encode() not in output or Path('signature').exists())):
            raise SystemExit('Unexpected failure handling: ' + label)
        if not expected:
            if result.returncode or output.count(b'PASS ') != 9:
                raise SystemExit('Fixture failed: ' + label + ' ' + str([x[:7] for x in output.splitlines()]))
            ssl('pkeyutl','-verify','-rawin','-pubin','-keyform','DER','-inkey','expected.der',
                '-in','message','-sigfile','signature')
        print('PASS fixture:',label)

    run('encrypted Ed25519 and exact password spaces', None)
    run('BOM CRLF and outer whitespace', None, b'\xef\xbb\xbf \t\n'+pem.replace(b'\n',b'\r\n')+b'  ')
    run('missing key','01',b'')
    run('missing password','01',pw=b'')
    run('password newline','02',pw=password+b'\n')
    run('literal escapes','03',pem.replace(b'\n',b'\\n'))
    run('unencrypted PEM','03',ssl('genpkey','-algorithm','ED25519'))
    run('file creation error','04',script=source.replace("dir='/dev/shm'", "dir='/dev/null/invalid'"))
    run('wrong password','05',pw=b'incorrect')
    run('wrong algorithm','06',ssl('genpkey','-algorithm','X25519','-aes-256-cbc','-pass','stdin',data=password+b'\n'))
    run('unauthorized key','07',public=pub[:-1]+bytes([pub[-1]^1]))
    Path('message').unlink()
    run('sign failure','08')
