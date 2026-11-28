using LUMOS.Sdk;
using LUMOS.UI;
using LUMOS.Core;

namespace LUMOS.App.Compass;

public static class AppModule
{
    public static readonly LumosAppManifest Manifest = new(
        Id: "compass",
        DisplayName: "Compass",
        Version: "1.0.0",
        Category: "Navigation",
        BrandHex: "#1E5D6B",
        IconGlyph: LumuiDesignTokens.Glyphs.Compass,
        RequiredPermissions: []);

    public static void Register() =>
        LumosAppRegistry.Register(Manifest, static (ctx, subArg) => new CompassLumosApp(ctx));

    private sealed class CompassLumosApp(ILumosAppContext ctx) : ILumosApp
    {
        private readonly LumosCompassApp _inner = new LumosCompassApp(ctx);

        public String AppId => Manifest.Id;
        public LumosAppManifest Manifest => AppModule.Manifest;
        public Boolean IsCapturingDrag => false;
        public Boolean PreferDarkStatusBar => false;
        public Boolean NeedsPeriodicTick => _inner.NeedsPeriodicTick;
        public Boolean ConsumeAsyncDirty() => false;
        public void Render(FramebufferCanvas fb, List<HitBox> hits, LiteTheme th, Int32 barH, Int32 navH) => _inner.Render(fb, hits, th, barH, navH);
        public Boolean HandleAction(HitBox hit, Int32 tapX = 0, Int32 tapY = 0) => _inner.HandleAction(hit.Action, hit.Param, hit.StrParam);
        public Boolean OnHardwareBack() => _inner.OnHardwareBack();
        public void OnVerticalScroll(Int32 deltaY) { _inner.Scroll(-deltaY); }
        public void OnHorizontalScroll(Int32 deltaX) {  }
        public Boolean TryBeginPointerDown(Int32 x, Int32 y) => false;
        public Boolean TryDragMove(Int32 x, Int32 y, Int32 dx, Int32 dy) => false;
        public Boolean TryDragEnd(Int32 x, Int32 y) => false;
        public Boolean TryHandleLongPress(Int32 x, Int32 y) => false;
        public void OnHardwareCameraFocus() {  }
        public void OnHardwareCameraShutter() {  }
        public String? DumpDiagnosticSummary() => null;
        public void Tick() { _inner.Tick(); }
        public void Dispose() {  }
    }
}
