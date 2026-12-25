# License texts of the bundled components

- `MIT.txt`, `Apache-2.0.txt`, `OFL-1.1.txt`: the general texts. The copyright holders are listed in
  [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).
- `components/`: license and notice files copied unchanged from the NuGet packages. `dotnet-runtime-10.0*.txt` come from
  `Microsoft.NETCore.App.Runtime.win-x64` 10.0.16; the texts in `win-arm64` are the same.

A test compares the notices with the packages that are really used, so a version bump without its notice fails.
