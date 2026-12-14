# Publishing Hollow Knight 8-Player Co-op v0.11.3

Build the tagged source using [the build instructions](BUILDING.md) and check the DLL against a clean build. Run the controlled tests. Package only `HollowKnightLocal8.dll` at the root of `HollowKnightLocal8-v0.11.3.zip`.

Publish the ZIP with the [release notes](RELEASE_NOTES_v0.11.3.md). Download the published asset and check both hashes against [SHA256SUMS.txt](../release/SHA256SUMS.txt).

Update the existing ModLinks entry to version `0.11.3.0` with the public ZIP URL and its SHA-256. Preserve all other fields. Verify that only two lines of ModLinks.xml change before submitting the pull request.
