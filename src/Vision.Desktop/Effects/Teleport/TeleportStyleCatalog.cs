using OpenCvSharp;

using Vision.Desktop.Effects.Teleport.Crows;
using Vision.Desktop.Effects.Teleport.Styles;

namespace Vision.Desktop.Effects.Teleport;

public static class TeleportStyleCatalog
{
    public static IReadOnlyList<ITeleportStyle> CreateAll() =>
    [
        new BlinkTeleportStyle(),
        new CrowTeleportStyle(new ProceduralCrowSprites()),
        new LightBeamTeleportStyle(),
        new SubstitutionTeleportStyle(),
        new VortexTeleportStyle(),
        new SmokeBurstTeleportStyle(),
        new FlashTeleportStyle(),
        new PortalTeleportStyle(),
        new LeafSwirlTeleportStyle(),
        new ApparitionTeleportStyle(),
        new LightningTeleportStyle(),
        new SpeedTeleportStyle(),
        new DigitalRainTeleportStyle(),
        new GlitchTeleportStyle(),
        new DustTeleportStyle(),
        new PixelateTeleportStyle(),
        new HoloBeamTeleportStyle(),
        new EnergyAuraTeleportStyle("supernova", "Style.Supernova", "☀️", AuraMode.Supernova, new Scalar(160, 235, 255), new Scalar(60, 175, 255)),
        new EnergyAuraTeleportStyle("energywave", "Style.EnergyWave", "💠", AuraMode.EnergyWave, new Scalar(255, 220, 70), new Scalar(255, 250, 200)),
        new EnergyAuraTeleportStyle("spiritaura", "Style.SpiritAura", "🦊", AuraMode.SpiritAura, new Scalar(60, 110, 255), new Scalar(90, 210, 255)),
        new EnergyAuraTeleportStyle("neonpulse", "Style.NeonPulse", "🌆", AuraMode.NeonPulse, new Scalar(235, 70, 255), new Scalar(255, 235, 60)),
        new EnergyAuraTeleportStyle("emerald", "Style.EmeraldSurge", "💚", AuraMode.EmeraldSurge, new Scalar(120, 255, 70), new Scalar(200, 255, 170)),
        new EnergyAuraTeleportStyle("voidimplosion", "Style.VoidImplosion", "🕳️", AuraMode.VoidImplosion, new Scalar(220, 60, 170), new Scalar(255, 130, 210)),
        new SliceWipeTeleportStyle("laserscan", "Style.LaserScan", "🔴", WipeMode.LaserScan, new Scalar(60, 60, 255)),
        new SliceWipeTeleportStyle("prismsplit", "Style.PrismSplit", "🌈", WipeMode.PrismSplit, new Scalar(255, 120, 255)),
        new SliceWipeTeleportStyle("curtaindrop", "Style.CurtainDrop", "🎭", WipeMode.CurtainDrop, new Scalar(110, 210, 255)),
        new SliceWipeTeleportStyle("apertureiris", "Style.ApertureIris", "📷", WipeMode.ApertureIris, new Scalar(90, 220, 255)),
        new SliceWipeTeleportStyle("venetian", "Style.VenetianBlinds", "🪟", WipeMode.VenetianBlinds, new Scalar(255, 225, 150)),
        new SliceWipeTeleportStyle("halftone", "Style.ComicHalftone", "💥", WipeMode.ComicHalftone, new Scalar(60, 225, 255)),
        new ParticleBurstTeleportStyle("confetti", "Style.Confetti", "🎉", BurstKind.Confetti),
        new ParticleBurstTeleportStyle("snowstorm", "Style.Snowstorm", "❄️", BurstKind.Snowstorm),
        new ParticleBurstTeleportStyle("sakura", "Style.Sakura", "🌸", BurstKind.Sakura),
        new ParticleBurstTeleportStyle("stardust", "Style.Stardust", "✨", BurstKind.Stardust),
        new ParticleBurstTeleportStyle("bubbles", "Style.Bubbles", "🫧", BurstKind.Bubbles),
        new ParticleBurstTeleportStyle("fireflies", "Style.Fireflies", "🪲", BurstKind.Fireflies),
        new ParticleBurstTeleportStyle("phantom", "Style.PhantomMist", "👻", BurstKind.PhantomMist),
        new DistortionWarpTeleportStyle("crtoff", "Style.CrtOff", "🖥️", WarpMode.CrtOff),
        new DistortionWarpTeleportStyle("waterripple", "Style.WaterRipple", "🌊", WarpMode.WaterRipple),
        new DistortionWarpTeleportStyle("mirage", "Style.HeatMirage", "🏜️", WarpMode.HeatMirage),
        new DistortionWarpTeleportStyle("rubber", "Style.RubberStretch", "🌀", WarpMode.RubberStretch),
        new DistortionWarpTeleportStyle("hyperspace", "Style.HyperspaceSpin", "🚀", WarpMode.HyperspaceSpin),
        new DistortionWarpTeleportStyle("seismic", "Style.SeismicShake", "🌋", WarpMode.SeismicShake),
        new DistortionWarpTeleportStyle("shatter", "Style.MirrorShatter", "🪞", WarpMode.MirrorShatter),
        new DistortionWarpTeleportStyle("ghostecho", "Style.GhostEcho", "👥", WarpMode.GhostEcho),
        new HoloHudTeleportStyle("radar", "Style.RadarSweep", "📡", HudMode.RadarSweep),
        new HoloHudTeleportStyle("dnahelix", "Style.DnaHelix", "🧬", HudMode.DnaHelix),
        new HoloHudTeleportStyle("wireframe", "Style.WireframeMesh", "🕸️", HudMode.WireframeMesh),
        new HoloHudTeleportStyle("thermal", "Style.ThermalCloak", "🔥", HudMode.ThermalCloak),
        new HoloHudTeleportStyle("xray", "Style.XRayPhase", "🩻", HudMode.XRayPhase),
        new HoloHudTeleportStyle("blueprint", "Style.CadBlueprint", "📐", HudMode.CadBlueprint),
        new HoloHudTeleportStyle("nightops", "Style.NightOps", "🕶️", HudMode.NightOps),
        new ElementalStrikeTeleportStyle("katana", "Style.KatanaSlash", "⚔️", StrikeMode.KatanaSlash),
        new ElementalStrikeTeleportStyle("meteor", "Style.MeteorImpact", "☄️", StrikeMode.MeteorImpact),
        new ElementalStrikeTeleportStyle("tornado", "Style.CycloneTornado", "🌪️", StrikeMode.CycloneTornado),
        new ElementalStrikeTeleportStyle("midasgold", "Style.MidasGold", "🏆", StrikeMode.MidasGold),
    ];
}
