"""passphrase_store.py - keeps the game telemetry passphrase in Windows Credential Manager.

Windows encrypts what it keeps there and ties it to the player's Windows account: another account on
the same computer cannot read it. The passphrase is never written to a file or a log by this project.

The player can see or delete the entry in Control Panel > Credential Manager > Windows Credentials,
under the name in TARGET, or run: python bridge/bridge_app.py --forget (SC-Telemetry-Bridge.exe --forget)

Uses the Windows API directly (advapi32), so the bridge needs no extra package.
"""
import ctypes
import sys
from ctypes import wintypes

# The entry's name in Credential Manager. Changing it would lose every player's saved passphrase.
TARGET = "SC Telemetry for SimHub/game telemetry passphrase"

CRED_TYPE_GENERIC = 1
CRED_PERSIST_LOCAL_MACHINE = 2  # kept across restarts, for this Windows account on this computer
ERROR_NOT_FOUND = 1168


class _Credential(ctypes.Structure):
    # Field order and types follow CREDENTIALW in wincred.h.
    _fields_ = [
        ("Flags", wintypes.DWORD),
        ("Type", wintypes.DWORD),
        ("TargetName", wintypes.LPWSTR),
        ("Comment", wintypes.LPWSTR),
        ("LastWritten", wintypes.FILETIME),
        ("CredentialBlobSize", wintypes.DWORD),
        ("CredentialBlob", ctypes.POINTER(ctypes.c_ubyte)),
        ("Persist", wintypes.DWORD),
        ("AttributeCount", wintypes.DWORD),
        ("Attributes", ctypes.c_void_p),
        ("TargetAlias", wintypes.LPWSTR),
        ("UserName", wintypes.LPWSTR),
    ]


def available():
    """True where Credential Manager exists, which is Windows only."""
    return sys.platform == "win32"


def _api():
    advapi = ctypes.WinDLL("advapi32", use_last_error=True)
    advapi.CredReadW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD,
                                 ctypes.POINTER(ctypes.POINTER(_Credential))]
    advapi.CredReadW.restype = wintypes.BOOL
    advapi.CredWriteW.argtypes = [ctypes.POINTER(_Credential), wintypes.DWORD]
    advapi.CredWriteW.restype = wintypes.BOOL
    advapi.CredDeleteW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD]
    advapi.CredDeleteW.restype = wintypes.BOOL
    advapi.CredFree.argtypes = [ctypes.c_void_p]
    advapi.CredFree.restype = None
    return advapi


def read(target=TARGET):
    """The saved passphrase, or None when there is none."""
    if not available():
        return None
    api = _api()
    found = ctypes.POINTER(_Credential)()
    if not api.CredReadW(target, CRED_TYPE_GENERIC, 0, ctypes.byref(found)):
        if ctypes.get_last_error() == ERROR_NOT_FOUND:
            return None
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        cred = found.contents
        return bytes(cred.CredentialBlob[:cred.CredentialBlobSize]).decode("utf-8")
    finally:
        api.CredFree(found)


def write(passphrase, target=TARGET):
    """Save the passphrase, replacing any saved before."""
    if not available():
        raise OSError("Windows Credential Manager is only on Windows")
    blob = passphrase.encode("utf-8")
    buffer = (ctypes.c_ubyte * len(blob)).from_buffer_copy(blob)
    cred = _Credential()
    cred.Type = CRED_TYPE_GENERIC
    cred.TargetName = target
    cred.Comment = "Star Citizen game telemetry passphrase, used by the SC Telemetry bridge"
    cred.CredentialBlobSize = len(blob)
    cred.CredentialBlob = ctypes.cast(buffer, ctypes.POINTER(ctypes.c_ubyte))
    cred.Persist = CRED_PERSIST_LOCAL_MACHINE
    cred.UserName = "SC Telemetry bridge"
    if not _api().CredWriteW(ctypes.byref(cred), 0):
        raise ctypes.WinError(ctypes.get_last_error())


def delete(target=TARGET):
    """Remove the saved passphrase. True if there was one."""
    if not available():
        return False
    if _api().CredDeleteW(target, CRED_TYPE_GENERIC, 0):
        return True
    if ctypes.get_last_error() == ERROR_NOT_FOUND:
        return False
    raise ctypes.WinError(ctypes.get_last_error())
