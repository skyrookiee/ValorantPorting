"""Headless checks for SEC-03 message-file allowlist/token/size validation.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_security.py
"""
import importlib.util
import os
import sys
import tempfile


def load_addon():
    package = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValorantPortingBlender"))
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def main():
    vp = load_addon()
    os.makedirs(vp.MESSAGE_ROOT, exist_ok=True)
    token = "security-test-token"
    with open(vp.SESSION_TOKEN_FILE, "w", encoding="utf-8") as file:
        file.write(token)
    valid = os.path.join(vp.MESSAGE_ROOT, "message-security.json")
    with open(valid, "w", encoding="utf-8") as file:
        file.write("{}")
    outside = os.path.join(tempfile.gettempdir(), "message-outside.json")
    with open(outside, "w", encoding="utf-8") as file:
        file.write("{}")
    oversized = os.path.join(vp.MESSAGE_ROOT, "message-oversized.json")
    with open(oversized, "wb") as file:
        file.truncate(vp.MAX_MESSAGE_FILE + 1)
    try:
        cases = [
            ("valid", vp.validate_message_file(valid, token), None),
            ("outside", vp.validate_message_file(outside, token), "outside"),
            ("wrong token", vp.validate_message_file(valid, "wrong"), "token"),
            ("oversize", vp.validate_message_file(oversized, token), "64 MB"),
        ]
        failed = 0
        for label, result, expected in cases:
            ok = result is None if expected is None else expected in (result or "")
            print("VP_SECURITY", label, "ok=", ok, "reason=", result)
            if not ok:
                failed += 1
        if failed:
            raise RuntimeError(f"message validation cases failed: {failed}")
        print("VP_SECURITY_OK", len(cases))
    finally:
        for path in (valid, outside, oversized):
            try:
                os.remove(path)
            except OSError:
                pass


if __name__ == "__main__":
    main()
