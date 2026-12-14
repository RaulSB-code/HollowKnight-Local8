# Validation for v0.11.3

The release DLL was built twice with .NET SDK 8.0.428 against Hollow Knight 1.5.78.11833 with Modding API 77. A clean build produced identical bytes. The install ZIP contains only that DLL. See [SHA-256 checksums](../release/SHA256SUMS.txt).

All 38 controlled suites passed on the stable source. Coverage includes room voting and cancellation, safe placement, controller input, SOUL reserves, skin selection and 447 translation keys across ten languages.

During preview testing in Unity, checks covered P1 and P2 returning from exits, texture bindings across six skins and prompt sizing in ten languages. The texture checks verify atlas selection without inspecting every rendered frame. The tests do not cover every physical controller, mod combination or room. Frame rates vary by setup.
