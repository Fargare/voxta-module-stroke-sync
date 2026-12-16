"""
Packs the scenarios as .voxpak, the format a module can install. Only Voxta writes that format, so this asks one to:

    python scenario/pack.py http://127.0.0.1:15399

Use a spare Voxta (a copy of the program folder with an empty Data folder and another port), not the one you play with:
the scenarios are imported into it, over the ones it has. Run build_scenario.py first, and this after every change of it.
"""
import io
import json
import sys
import urllib.request
import uuid
import zipfile

from build_scenario import OUTPUTS, PACKED


def call(url, data=None, content_type=None):
    req = urllib.request.Request(url, data=data, headers={"Content-Type": content_type} if content_type else {})
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def main(server: str):
    packed = {}
    for output in OUTPUTS:
        text = output.json.read_text(encoding="utf-8")
        scenario = json.loads(text)
        folder = f"Scenarios/{scenario['Id']}/"
        buf = io.BytesIO()
        with zipfile.ZipFile(buf, "w", zipfile.ZIP_DEFLATED) as z:
            z.writestr(folder + "scenario.json", json.dumps({"$type": "scenario", **scenario}))
            for path, file in output.files.items():
                z.write(file, folder + path)
        boundary = uuid.uuid4().hex
        body = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="scenario.voxpkg"\r\n'
                "Content-Type: application/octet-stream\r\n\r\n").encode() + buf.getvalue() + f"\r\n--{boundary}--\r\n".encode()
        result = json.loads(call(server + "/api/import?overwrite=Overwrite", body, f"multipart/form-data; boundary={boundary}"))
        assert [e["id"] for e in result["entries"]] == [scenario["Id"]], result
        pak = call(f"{server}/api/scenarios/{scenario['Id']}/download?contentType=application/vnd.voxta.pak&spec=voxta")
        assert pak.startswith(b"VOXPAK"), pak[:100]
        output.pak.write_bytes(pak)
        packed[output.name] = output.digests(text)
        print(output.pak.name, scenario["Version"], len(pak))
    PACKED.write_text(json.dumps(packed, indent=2) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main(sys.argv[1].rstrip("/"))
