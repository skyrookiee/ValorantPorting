"""Headless check that the add-on emits app-readable import receipts (BL-04).

Run:
  blender.exe -b --factory-startup --python tests/blender/test_receipts.py
"""
import importlib.util
import json
import os
import socket
import sys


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
    listener = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    listener.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    listener.bind(("localhost", vp.SELECTION_PORT))
    listener.settimeout(5.0)
    try:
        vp.send_receipt("receipt-test", "imported", "ok")
        data, _ = listener.recvfrom(65535)
        text = data.decode("utf-8")
        print("VP_RECEIPT_RAW", text)
        if not text.startswith("VP_RECEIPT|"):
            raise RuntimeError("receipt prefix missing")
        payload = json.loads(text[len("VP_RECEIPT|"):])
        if payload.get("MessageId") != "receipt-test" or payload.get("Status") != "imported":
            raise RuntimeError(f"unexpected receipt: {payload}")
        vp.send_receipt("receipt-fail", "failed", "bad import")
        data, _ = listener.recvfrom(65535)
        payload = json.loads(data.decode("utf-8")[len("VP_RECEIPT|"):])
        if payload.get("Status") != "failed":
            raise RuntimeError(f"unexpected failure receipt: {payload}")
        print("VP_RECEIPT_OK", payload.get("MessageId"), payload.get("Status"))
    finally:
        listener.close()


if __name__ == "__main__":
    main()
