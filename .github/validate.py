"""Check release inputs without distributing White Knuckle's assemblies."""
import json
import struct
import subprocess
from pathlib import Path

manifest = json.loads(Path("manifest.json").read_text(encoding="utf-8"))
project = json.loads(subprocess.check_output([
    "dotnet", "msbuild", "GrappleBound.csproj", "-nologo", "-p:Configuration=Release",
    "-t:GeneratePluginVersion", "-getProperty:Version,AssemblyName,IntermediateOutputPath",
    "-getItem:EmbeddedResource",
]))
props = project["Properties"]
version = manifest["version_number"]
out = Path(props["IntermediateOutputPath"].replace("\\", "/"))
assert manifest["name"] == props["AssemblyName"], "Package and assembly names differ"
assert version == props["Version"], "Manifest and assembly versions differ"
assert f'Version = "{version}"' in (out / "BuildInfo.g.cs").read_text(), "Plugin version mismatch"
for name in ("README.md", "LICENSE"):
    assert Path(name).read_text(encoding="utf-8").strip(), f"Empty {name}"


def check_png(path, size):
    header = path.read_bytes()[:24]
    assert header.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack(">II", header[16:]) == size, path


check_png(Path("icon.png"), (256, 256))
sizes = {"BindingFrame.png": (32, 32), "Infusion.png": (32, 32), "InfusionCard.png": (64, 128)}
for resource in project["Items"]["EmbeddedResource"]:
    path = Path(resource["FullPath"])
    assert resource["LogicalName"] == "GrappleBound." + path.name, path
    check_png(path, sizes.pop(path.name))
assert not sizes, f"Missing artwork: {list(sizes)}"
print(f"Verified Grapple Bound {version} package metadata and artwork")
