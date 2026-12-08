"""Fails if a published app serves a stylesheet or script of the Trailblazor packages uncompressed at the fingerprinted
URL its pages use. Takes the app's published endpoints file, <app>.staticwebassets.endpoints.json."""
import json
import re
import sys

with open(sys.argv[1], encoding="utf-8") as file:
    endpoints = [endpoint for endpoint in json.load(file)["Endpoints"]
                 if re.match(r"_content/Trailblazor(\.PdfViewer)?/.+\.(css|m?js)$", endpoint["Route"])]

fingerprinted = {endpoint["Route"] for endpoint in endpoints
                 if any(item["Name"] == "fingerprint" for item in endpoint["EndpointProperties"])}
compressed = {endpoint["Route"] for endpoint in endpoints
              if any(item["Value"] == "br" for item in endpoint["Selectors"])}

# One file of each package, so a change that leaves a package out can't pass.
for name in ("Trailblazor/trailblazor", "Trailblazor.PdfViewer/tb-pdf-viewer"):
    if not any(route.startswith(f"_content/{name}.") for route in fingerprinted):
        sys.exit(f"The app has no fingerprinted {name} file.")

missing = sorted(fingerprinted - compressed)
if missing:
    sys.exit("\n".join([f"{len(missing)} of {len(fingerprinted)} files aren't served compressed:", *missing]))
print(f"All {len(fingerprinted)} files are served compressed.")
