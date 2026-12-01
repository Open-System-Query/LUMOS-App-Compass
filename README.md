# LUMOS-App-Compass

Magnetic compass and orientation utility for [LUMOS](https://github.com/Open-System-Query/lumos).

[![License: GPL-3.0-only](https://img.shields.io/badge/License-GPL--3.0--only-blue.svg)](LICENSE)

<p>
  <img src="docs/media/preview.png" alt="LUMOS Compass" width="280" />
</p>

---

## Features

- Live rotating compass rose and cardinal heading readout driven by device magnetometer and accelerometer sensors.
- Tilt-compensated heading calculation, calibration status indicator, and a **Sensors** view showing live IMU, ambient light, proximity, GNSS/location, and power telemetry.
- Drives the Compass live tile on Start.

## Manifest

| Field | Value |
| --- | --- |
| **App ID** | `compass` |
| **Category** | Navigation |
| **Permissions** | None |
| **SDK Services** | `Display`, `Sensors` |

## Building

Built independently against `LUMOS.Sdk` and packaged as a `.lumos` app:

```sh
# Standalone check
dotnet build Source/LUMOS.App.Compass/LUMOS.App.Compass.csproj -c Release

# Package and install over USB
ldb pack . ./compass.lumos
ldb install ./compass.lumos
```

## License

GPL-3.0-only. See [LICENSE](LICENSE).
