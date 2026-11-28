using System.Globalization;
using LUMOS.UI;
using LUMOS.Core;

using LUMOS.Sdk;
namespace LUMOS.App.Compass;

/// <summary>
/// 100% Pure .NET 11 NativeAOT Compass, Bubble Spirit Level &amp; Live Hardware Sensors app
/// for LUMOS OS, powered by real Nokia Lumia 1520 RM-940 Linux IIO silicon:
/// ALPS HSCDTD008A magnetometer, ST LIS2HH12 accelerometer, ST L3G4ISH gyroscope,
/// Avago APDS-9930 ambient light/proximity, PM8941 VADC/IADC, and Qualcomm TSENS thermals.
/// </summary>
public sealed class LumosCompassApp
{
    private readonly ILumosAppContext _rt;
    private Int32 _tab; // 0=Compass, 1=Level, 2=Sensors
    private Boolean _paused;
    private Boolean _overflowOpen;
    private Int64 _lastPollMs;
    private HardwareSensorsSnapshot _snap;
    private Double _smoothHeading;
    private Boolean _headingInit;
    private Double _pitchZeroOffset;
    private Double _rollZeroOffset;
    private Int32 _sensorsScrollPx;
    private Int32 _sensorsContentH;
    private Int32 _sensorsViewH;

    public Boolean NeedsPeriodicTick => !_paused;

    public LumosCompassApp(ILumosAppContext rt)
    {
        _rt = rt;
        _rt.Sensors.RequestRefresh();
        _snap = _rt.Sensors.ReadSnapshot();
        _smoothHeading = _snap.HeadingDegrees;
        _headingInit = _snap.HasMag;
        _lastPollMs = Environment.TickCount64;
    }

    public Boolean OnHardwareBack()
    {
        if (_overflowOpen)
        {
            _overflowOpen = false;
            return true;
        }

        if (_tab != 0)
        {
            _tab = 0;
            _sensorsScrollPx = 0;
            return true;
        }

        return false;
    }

    public void Scroll(Int32 deltaY)
    {
        if (_tab == 2)
        {
            Int32 viewH = _sensorsViewH > 0 ? _sensorsViewH : Math.Max(_rt.Display.Canvas.Sc(140), _rt.Display.Canvas.Height - _rt.Display.NavBarHeight - LumuiChrome.AppBarHeight(_rt.Display.Canvas) - LumuiChrome.StatusBarHeight(_rt.Display.Canvas));
            Int32 maxScroll = Math.Max(0, _sensorsContentH - viewH);
            _sensorsScrollPx = Math.Clamp(_sensorsScrollPx + deltaY, 0, maxScroll);
        }
    }

    public void Tick()
    {
        if (_paused)
        {
            return;
        }

        Int64 now = Environment.TickCount64;
        if (now - _lastPollMs < 110)
        {
            return;
        }

        _lastPollMs = now;
        PollNow();
    }

    private void PollNow()
    {
        _rt.Sensors.RequestRefresh();
        _rt.Location.RequestRefresh();
        _snap = _rt.Sensors.ReadSnapshot();
        if (_snap.HasMag)
        {
            if (!_headingInit)
            {
                _smoothHeading = _snap.HeadingDegrees;
                _headingInit = true;
            }
            else
            {
                // Shortest-arc circular exponential smoothing
                Double diff = ((_snap.HeadingDegrees - _smoothHeading + 540.0) % 360.0) - 180.0;
                _smoothHeading = ((_smoothHeading + (diff * 0.30)) % 360.0 + 360.0) % 360.0;
            }
        }
    }

    public Boolean HandleAction(LiteAction action, Int32 param, String? strParam)
    {
        switch (action)
        {
            case LiteAction.CompassTab:
                _overflowOpen = false;
                _tab = Math.Clamp(param, 0, 2);
                _sensorsScrollPx = 0;
                PollNow();
                return true;

            case LiteAction.CompassTogglePause:
                _overflowOpen = false;
                _paused = !_paused;
                if (!_paused) PollNow();
                return true;

            case LiteAction.CompassZeroLevel:
                _overflowOpen = false;
                if (param == 0)
                {
                    _pitchZeroOffset = _snap.PitchDegrees;
                    _rollZeroOffset = _snap.RollDegrees;
                }
                else
                {
                    _pitchZeroOffset = 0.0;
                    _rollZeroOffset = 0.0;
                }

                return true;

            case LiteAction.CompassRefresh:
                _overflowOpen = false;
                PollNow();
                return true;

            case LiteAction.AppBarToggleOverflow:
                _overflowOpen = !_overflowOpen;
                return true;

            default:
                return false;
        }
    }

    public void Render(FramebufferCanvas fb, List<HitBox> hits, LiteTheme th, Int32 barH, Int32 navH)
    {
        Int32 pad = LumuiChrome.PagePad(fb);
        Int32 fw = fb.Width - (pad * 2);
        Int32 appBarH = LumuiChrome.AppBarHeight(fb);
        Int32 contentBottom = fb.Height - navH - appBarH;

        fb.FillRect(0, 0, fb.Width, fb.Height, th.Bg);
        if (_tab == 2)
        {
            fb.SetClip(0, barH, fb.Width, contentBottom);
            Int32 startY = barH - _sensorsScrollPx;
            Int32 sy = LumuiChrome.DrawPageHeader(fb, hits, th, startY, "INSTRUMENTS", "Compass", clipTopMinY: barH);
            sy = LumuiChrome.DrawPivotHeader(fb, hits, th, sy, ["Compass", "Level", "Sensors"], _tab, LiteAction.CompassTab, clipTopMinY: barH, clipBotMaxY: contentBottom);
            Int32 endY = RenderSensorsPivot(fb, th, pad, fw, sy, barH, contentBottom);
            _sensorsContentH = Math.Max(0, (endY - startY) + fb.Sc(12));
            _sensorsViewH = Math.Max(1, contentBottom - barH);
            LumuiChrome.DrawScrollbar(fb, th, barH, contentBottom, _sensorsContentH, _sensorsScrollPx);
            fb.ResetClip();
        }
        else
        {
            Int32 y = LumuiChrome.DrawPageHeader(fb, hits, th, barH, "INSTRUMENTS", "Compass");
            y = LumuiChrome.DrawPivotHeader(fb, hits, th, y, ["Compass", "Level", "Sensors"], _tab, LiteAction.CompassTab);
            if (_tab == 0)
            {
                RenderCompassPivot(fb, th, pad, fw, y, contentBottom);
            }
            else
            {
                RenderLevelPivot(fb, th, pad, fw, y, contentBottom);
            }
        }

        LumuiAppBarSpec spec = new(
            Actions:
            [
                new LumuiAppBarActionSpec("compass", LumuiDesignTokens.Glyphs.Compass, "Compass", IsActive: _tab == 0),
                new LumuiAppBarActionSpec("level", LumuiDesignTokens.Glyphs.Sliders, "Level", IsActive: _tab == 1),
                new LumuiAppBarActionSpec("sensors", LumuiDesignTokens.Glyphs.Microchip, "Sensors", IsActive: _tab == 2),
                new LumuiAppBarActionSpec("pause", _paused ? LumuiDesignTokens.Glyphs.Play : LumuiDesignTokens.Glyphs.Pause, _paused ? "Resume" : "Hold", IsActive: _paused)
            ],
            MenuItems:
            [
                new LumuiAppBarMenuItemSpec("zero", "Zero level to current angle", LumuiDesignTokens.Glyphs.Check),
                new LumuiAppBarMenuItemSpec("reset_zero", "Reset level calibration", LumuiDesignTokens.Glyphs.Refresh),
                new LumuiAppBarMenuItemSpec("refresh", "Refresh sensor readings", LumuiDesignTokens.Glyphs.Bolt)
            ]);

        LumuiChrome.DrawAppBarFromSpec(
            fb,
            hits,
            th,
            navH,
            spec,
            _overflowOpen,
            id => id switch
            {
                "compass" => (LiteAction.CompassTab, 0, null),
                "level" => (LiteAction.CompassTab, 1, null),
                "sensors" => (LiteAction.CompassTab, 2, null),
                "pause" => (LiteAction.CompassTogglePause, 0, null),
                "zero" => (LiteAction.CompassZeroLevel, 0, null),
                "reset_zero" => (LiteAction.CompassZeroLevel, 1, null),
                "refresh" => (LiteAction.CompassRefresh, 0, null),
                _ => (LiteAction.None, 0, null)
            });
    }

    private void RenderCompassPivot(FramebufferCanvas fb, LiteTheme th, Int32 pad, Int32 fw, Int32 topY, Int32 bottomY)
    {
        Int32 availH = bottomY - topY;
        Int32 cx = fb.Width / 2;
        Int32 dialR = Math.Min((fw / 2) - fb.Sc(14), Math.Max(fb.Sc(108), (availH / 2) - fb.Sc(92)));
        Int32 cy = topY + dialR + fb.Sc(30);

        Double heading = _snap.HasMag ? _smoothHeading : 0.0;
        String cardinal = _rt.Sensors.DegreesToCardinal(heading);

        // Fixed top lubber line pointing straight up
        Int32 lubTop = cy - dialR - fb.Sc(18);
        fb.DrawThickLine(cx, lubTop, cx, cy - dialR - fb.Sc(4), fb.Sc(2.6f), th.Accent);

        // Subtle filled face + outer precision rings
        fb.FillCircle(cx, cy, dialR, th.Surface);
        fb.CircleOutline(cx, cy, dialR, fb.Sc(1.5f), th.Hairline);
        fb.CircleOutline(cx, cy, dialR - fb.Sc(26), fb.Sc(1.0f), WithAlpha(th.Hairline, 120));

        // Rotating degree ticks & cardinal letters (rotate opposite heading so North moves around dial)
        Double rotRad = -heading * (Math.PI / 180.0);
        for (Int32 deg = 0; deg < 360; deg += 5)
        {
            Double ang = ((deg - 90.0) * (Math.PI / 180.0)) + rotRad;
            Double cosA = Math.Cos(ang);
            Double sinA = Math.Sin(ang);
            Boolean isCardinal = (deg % 90) == 0;
            Boolean isMajor = (deg % 30) == 0;
            Boolean isMed = (deg % 10) == 0;

            Int32 outerR = dialR - fb.Sc(4);
            Int32 innerR = isCardinal ? (dialR - fb.Sc(22)) : (isMajor ? (dialR - fb.Sc(16)) : (isMed ? (dialR - fb.Sc(11)) : (dialR - fb.Sc(7))));
            Single thick = isCardinal ? fb.Sc(2.2f) : (isMajor ? fb.Sc(1.5f) : fb.Sc(1.0f));
            UInt32 tickCol = deg == 0 ? th.Accent : (isMajor ? th.Ink : th.Ink2);

            fb.DrawThickLine(
                (Single)(cx + (outerR * cosA)),
                (Single)(cy + (outerR * sinA)),
                (Single)(cx + (innerR * cosA)),
                (Single)(cy + (innerR * sinA)),
                thick,
                tickCol);

            if (isCardinal)
            {
                String lbl = deg switch { 0 => "N", 90 => "E", 180 => "S", _ => "W" };
                Int32 lblR = dialR - fb.Sc(40);
                Int32 px = fb.Sc(16);
                Int32 lw = fb.MeasureText(lbl, px, 1);
                Int32 lx = (Int32)Math.Round(cx + (lblR * cosA)) - (lw / 2);
                Int32 ly = (Int32)Math.Round(cy + (lblR * sinA)) + (px / 3);
                fb.DrawText(lx, ly, lbl, px, 1, deg == 0 ? th.Accent : th.Ink, lw + 8);
            }
        }

        // Precision needle pointing to Magnetic North
        Double nAng = (-90.0 * (Math.PI / 180.0)) + rotRad;
        Double nCos = Math.Cos(nAng);
        Double nSin = Math.Sin(nAng);
        Int32 needleLen = dialR - fb.Sc(58);
        Int32 tailLen = fb.Sc(28);
        fb.DrawThickLine(cx, cy, (Single)(cx + (needleLen * nCos)), (Single)(cy + (needleLen * nSin)), fb.Sc(3.5f), th.Accent);
        fb.DrawThickLine(cx, cy, (Single)(cx - (tailLen * nCos)), (Single)(cy - (tailLen * nSin)), fb.Sc(2.5f), th.Ink2);
        fb.FillCircle(cx, cy, fb.Sc(6), th.Bg);
        fb.CircleOutline(cx, cy, fb.Sc(6), fb.Sc(2.0f), th.Ink);

        // Large editorial numeric heading + cardinal readout below dial
        Int32 readY = cy + dialR + fb.Sc(46);
        String degStr = _snap.HasMag ? $"{Math.Round(heading):0}° {cardinal}" : LumuiLocale.T("No magnetometer");
        Int32 degPx = fb.Sc(_snap.HasMag ? 34 : 20);
        Int32 dw = fb.MeasureText(degStr, degPx, 2);
        fb.DrawText(cx - (dw / 2), readY, degStr, degPx, 2, th.Ink, fw);

        // Compact 3-column summary card (Field | Tilt | Status)
        Int32 cardY = readY + fb.Sc(18);
        Int32 cardH = Math.Min(fb.Sc(72), Math.Max(fb.Sc(56), bottomY - cardY - fb.Sc(10)));
        if (cardH >= fb.Sc(50))
        {
            Int32 gap = fb.Sc(8);
            Int32 colW = (fw - (gap * 2)) / 3;
            DrawMiniMetric(fb, th, pad, cardY, colW, cardH, "FIELD", _snap.HasMag ? $"{_snap.MagFieldUt:F1} µT" : "—");
            DrawMiniMetric(fb, th, pad + colW + gap, cardY, colW, cardH, "TILT", _snap.HasAccel ? $"{_snap.PitchDegrees:+0.0;-0.0;0.0}°" : "—");
            DrawMiniMetric(fb, th, pad + ((colW + gap) * 2), cardY, colW, cardH, "STATUS", LumuiLocale.T(_paused ? "Held" : "Live"));
        }
    }

    private void RenderLevelPivot(FramebufferCanvas fb, LiteTheme th, Int32 pad, Int32 fw, Int32 topY, Int32 bottomY)
    {
        Int32 availH = bottomY - topY;
        Int32 cx = fb.Width / 2;
        Int32 ringR = Math.Min((fw / 2) - fb.Sc(18), Math.Max(fb.Sc(106), (availH / 2) - fb.Sc(92)));
        Int32 cy = topY + ringR + fb.Sc(26);

        Double pitch = _snap.PitchDegrees - _pitchZeroOffset;
        Double roll = _snap.RollDegrees - _rollZeroOffset;
        Double totalTilt = Math.Sqrt((pitch * pitch) + (roll * roll));
        Boolean isLevel = _snap.HasAccel && totalTilt <= 1.5;

        UInt32 okCol = FramebufferCanvas.Hex(0x1F8A56);
        UInt32 activeCol = isLevel ? okCol : th.Accent;

        // Bullseye circular level face
        fb.FillCircle(cx, cy, ringR, th.Surface);
        fb.CircleOutline(cx, cy, ringR, fb.Sc(2.0f), isLevel ? okCol : th.Hairline);
        fb.CircleOutline(cx, cy, (ringR * 2) / 3, fb.Sc(1.0f), WithAlpha(th.Hairline, 130));
        fb.CircleOutline(cx, cy, ringR / 3, fb.Sc(1.0f), WithAlpha(th.Hairline, 130));

        // Crosshair axes
        fb.DrawThickLine(cx - ringR + fb.Sc(10), cy, cx + ringR - fb.Sc(10), cy, fb.Sc(1.0f), WithAlpha(th.Hairline, 160));
        fb.DrawThickLine(cx, cy - ringR + fb.Sc(10), cx, cy + ringR - fb.Sc(10), fb.Sc(1.0f), WithAlpha(th.Hairline, 160));

        // Bubble position clamped inside ring (±45° full deflection)
        Int32 bubbleR = fb.Sc(22);
        Double maxTravel = ringR - bubbleR - fb.Sc(8);
        Double nx = Math.Clamp(roll / 45.0, -1.0, 1.0);
        Double ny = Math.Clamp(-pitch / 45.0, -1.0, 1.0);
        Double norm = Math.Sqrt((nx * nx) + (ny * ny));
        if (norm > 1.0)
        {
            nx /= norm;
            ny /= norm;
        }

        Int32 bx = cx + (Int32)Math.Round(nx * maxTravel);
        Int32 by = cy + (Int32)Math.Round(ny * maxTravel);
        fb.FillCircle(bx, by, bubbleR, WithAlpha(activeCol, 225));
        fb.CircleOutline(bx, by, bubbleR, fb.Sc(1.6f), FramebufferCanvas.Hex(0xFFFFFF));

        // Center target circle
        fb.CircleOutline(cx, cy, bubbleR + fb.Sc(3), fb.Sc(1.5f), isLevel ? okCol : th.Ink);

        // Numeric angle readout below
        Int32 readY = cy + ringR + fb.Sc(44);
        String tiltText = _snap.HasAccel ? (isLevel ? $"{LumuiLocale.T("Level")} · 0.0°" : $"{totalTilt:F1}°") : LumuiLocale.T("No accelerometer");
        Int32 tiltPx = fb.Sc(_snap.HasAccel ? 30 : 19);
        Int32 tw = fb.MeasureText(tiltText, tiltPx, 2);
        fb.DrawText(cx - (tw / 2), readY, tiltText, tiltPx, 2, isLevel ? okCol : th.Ink, fw);

        Int32 cardY = readY + fb.Sc(18);
        Int32 cardH = Math.Min(fb.Sc(72), Math.Max(fb.Sc(56), bottomY - cardY - fb.Sc(10)));
        if (cardH >= fb.Sc(50))
        {
            Int32 gap = fb.Sc(8);
            Int32 colW = (fw - (gap * 2)) / 3;
            DrawMiniMetric(fb, th, pad, cardY, colW, cardH, "PITCH", _snap.HasAccel ? $"{pitch:+0.0;-0.0;0.0}°" : "—");
            DrawMiniMetric(fb, th, pad + colW + gap, cardY, colW, cardH, "ROLL", _snap.HasAccel ? $"{roll:+0.0;-0.0;0.0}°" : "—");
            DrawMiniMetric(fb, th, pad + ((colW + gap) * 2), cardY, colW, cardH, "GRAVITY", _snap.HasAccel ? $"{_snap.AccelMagnitudeG:F2} g" : "—");
        }
    }

    private Int32 RenderSensorsPivot(FramebufferCanvas fb, LiteTheme th, Int32 pad, Int32 fw, Int32 startY, Int32 clipTop, Int32 bottomY)
    {
        Int32 y = startY;
        Int32 gap = fb.Sc(10);

        y = DrawSensorCard(
            fb, th, pad, y, fw, clipTop, bottomY,
            "ACCELEROMETER",
            _snap.HasAccel ? $"{_snap.AccelMagnitudeG:F2} g" : "Unavailable",
            _snap.HasAccel
                ? $"X {_snap.AccelX:+0.00;-0.00;0.00}   Y {_snap.AccelY:+0.00;-0.00;0.00}   Z {_snap.AccelZ:+0.00;-0.00;0.00} m/s²"
                : "Not available",
            _snap.HasAccel) + gap;

        y = DrawSensorCard(
            fb, th, pad, y, fw, clipTop, bottomY,
            "GYROSCOPE",
            _snap.HasGyro ? "Motion sensor" : "Unavailable",
            _snap.HasGyro
                ? $"X {_snap.GyroXDps:+0.0;-0.0;0.0}   Y {_snap.GyroYDps:+0.0;-0.0;0.0}   Z {_snap.GyroZDps:+0.0;-0.0;0.0} °/s"
                : "Not available",
            _snap.HasGyro) + gap;

        y = DrawSensorCard(
            fb, th, pad, y, fw, clipTop, bottomY,
            "MAGNETOMETER",
            _snap.HasMag ? $"{_snap.MagFieldUt:F1} µT · {_snap.MagTempCelsius:F0}°C" : "Unavailable",
            _snap.HasMag
                ? $"X {_snap.MagXUt:+0.0;-0.0;0.0}   Y {_snap.MagYUt:+0.0;-0.0;0.0}   Z {_snap.MagZUt:+0.0;-0.0;0.0} µT"
                : "Not available",
            _snap.HasMag) + gap;

        y = DrawSensorCard(
            fb, th, pad, y, fw, clipTop, bottomY,
            "LIGHT & PROXIMITY",
            _snap.HasLightProx ? (_snap.ProximityNear ? "Covered / Near" : "Clear / Far") : "Unavailable",
            _snap.HasLightProx
                ? $"{_snap.AmbientLux} lux"
                : "Not available",
            _snap.HasLightProx) + gap;

        Boolean locEnabled = _rt.Location.IsEnabled;
        LocationFix loc = _rt.Location.ReadLastFix();
        String locHeadline = !locEnabled
            ? "Location off"
            : (loc.HasFix
                ? $"{loc.Latitude:F5}°, {loc.Longitude:F5}°"
                : (_rt.Location.HasHardwareGnss ? "Finding your location..." : "Unavailable"));
        String locDetail = !locEnabled
            ? "Enable Location in Action Center or Settings"
            : (loc.HasFix
                ? $"±{loc.AccuracyMeters:F0} m · {loc.AltitudeMeters:F0} m · {loc.Satellites} satellites"
                : (loc.Satellites > 0 ? $"{loc.Satellites} satellites" : "Searching for satellites..."));
        y = DrawSensorCard(
            fb, th, pad, y, fw, clipTop, bottomY,
            "LOCATION",
            locHeadline,
            locDetail,
            locEnabled && (loc.HasFix || loc.Satellites > 0)) + gap;

        String chgState = LumuiLocale.T(_snap.BatteryCharging ? "Charging" : "Discharging");
        return DrawSensorCard(
            fb, th, pad, y, fw, clipTop, bottomY,
            "BATTERY & TEMPERATURE",
            $"{_snap.BatteryPercent}% · {chgState}",
            $"{_snap.BatteryMillivolts / 1000.0:F2} V   ·   {_snap.CpuTempCelsius:F1}°C",
            true);
    }

    private static Int32 DrawSensorCard(
        FramebufferCanvas fb,
        LiteTheme th,
        Int32 x,
        Int32 y,
        Int32 w,
        Int32 clipTop,
        Int32 clipBottom,
        String kicker,
        String headline,
        String detail,
        Boolean online)
    {
        Int32 h = fb.Sc(78);
        if (y + h > clipTop && y < clipBottom)
        {
            fb.FillRect(x, y, w, h, th.Surface);
            fb.FillRect(x, y, fb.Sc(3), h, online ? th.Accent : th.Hairline);
            fb.DrawText(x + fb.Sc(14), y + fb.Sc(20), LumuiText.Eyebrow(LumuiLocale.T(kicker)), fb.Sc(10), 1, online ? th.InkAccent : th.Ink2, w - fb.Sc(24));
            fb.DrawText(x + fb.Sc(14), y + fb.Sc(43), LumuiLocale.T(headline), fb.Sc(14.5f), 1, th.Ink, w - fb.Sc(24));
            fb.DrawText(x + fb.Sc(14), y + fb.Sc(64), LumuiLocale.T(detail), fb.Sc(12.0f), 7, th.Ink2, w - fb.Sc(24));
        }

        return y + h;
    }

    private static void DrawMiniMetric(FramebufferCanvas fb, LiteTheme th, Int32 x, Int32 y, Int32 w, Int32 h, String kicker, String value)
    {
        fb.FillRect(x, y, w, h, th.Surface);
        fb.FillRect(x, y, w, fb.Sc(2), th.Accent);
        fb.DrawText(x + fb.Sc(10), y + fb.Sc(21), LumuiText.Eyebrow(LumuiLocale.T(kicker)), fb.Sc(9.5f), 1, th.Ink2, w - fb.Sc(16));
        fb.DrawText(x + fb.Sc(10), y + fb.Sc(48), LumuiLocale.T(value), fb.Sc(16), 1, th.Ink, w - fb.Sc(16));
    }

    private static UInt32 WithAlpha(UInt32 argb, Byte alpha) => (argb & 0x00FFFFFFU) | ((UInt32)alpha << 24);
}
