# MinaCalc native bridge

Vendored from Etterna (MIT, see `vendor/Etterna/LICENSE`) at commit
`2d706147cc4bcf95a8ceb24dc4f4129be207f803`.

- `vendor/Etterna/MinaCalc/` contains the MinaCalc sources unchanged except one
  `#if !defined(STANDALONE_CALC)` guard in `MinaCalc.cpp` around the debug
  `load_calc_params_from_disk` call so the calculator can be built as a
  standalone shared library.
- `MinaCalcBridge.cpp` exposes a tiny C ABI used by `MinaCalcInterop.cs` in
  `osu.Game/Practice`.
- `minacalc.dll` is the prebuilt Windows x64 shared library (GCC 16, C++20,
  static libgcc/libstdc++, `-DSTANDALONE_CALC -DMINADLL_COMPILE`).

## Rebuilding

```powershell
# build.ps1 expects a modern g++ (C++20) on PATH, e.g. w64devkit
.\build.ps1
```

Outputs `minacalc.dll` next to this script and copies it to
`osu.Game/Practice/Native/minacalc.dll`.
