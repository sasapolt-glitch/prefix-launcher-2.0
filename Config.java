package com.prefix.visuals;

import com.google.gson.Gson;
import com.google.gson.GsonBuilder;
import net.fabricmc.loader.api.FabricLoader;

import java.nio.file.Files;
import java.nio.file.Path;

public final class Config {
    public static boolean enabled = true, hud = true, keys = true, panel = true, glow = true, bars = false,
            toasts = true, hint = true, ambient = true, trail = false, hit = true, sky = true, zoom = true, textures = true;
    public static int ambientMode = 0, density = 4, accent = 0xA855F7;
    public static boolean ownNick = true, nicksHud = true, freecam = true, fullbright = false;
    public static int freecamSpeed = 4;

    private static final Gson GSON = new GsonBuilder().setPrettyPrinting().create();
    private static final Path FILE = FabricLoader.getInstance().getConfigDir().resolve("prefix-visuals.json");

    private static class Data {
        boolean enabled = true, hud = true, keys = true, panel = true, glow = true, bars = false,
                toasts = true, hint = true, ambient = true, trail = false, hit = true, sky = true, zoom = true, textures = true;
        int ambientMode = 0, density = 4, accent = 0xA855F7;
        boolean ownNick = true, nicksHud = true, freecam = true, fullbright = false;
        int freecamSpeed = 4;
    }

    private Config() {}

    public static void load() {
        try {
            if (!Files.exists(FILE)) return;
            Data d = GSON.fromJson(Files.readString(FILE), Data.class);
            if (d == null) return;
            apply(d);
        } catch (Exception ignored) {
        }
    }

    private static void apply(Data d) {
        enabled = d.enabled; hud = d.hud; keys = d.keys; panel = d.panel; glow = d.glow; bars = d.bars;
        toasts = d.toasts; hint = d.hint; ambient = d.ambient; trail = d.trail; hit = d.hit; sky = d.sky;
        zoom = d.zoom; textures = d.textures;
        ambientMode = Math.max(0, Math.min(3, d.ambientMode));
        density = Math.max(1, Math.min(10, d.density));
        accent = d.accent & 0xFFFFFF;
        ownNick = d.ownNick; nicksHud = d.nicksHud; freecam = d.freecam; fullbright = d.fullbright;
        freecamSpeed = Math.max(1, Math.min(10, d.freecamSpeed));
    }

    public static void reset() {
        apply(new Data());
        save();
    }

    public static void save() {
        Data d = new Data();
        d.enabled = enabled; d.hud = hud; d.keys = keys; d.panel = panel; d.glow = glow; d.bars = bars;
        d.toasts = toasts; d.hint = hint; d.ambient = ambient; d.trail = trail; d.hit = hit; d.sky = sky;
        d.zoom = zoom; d.textures = textures;
        d.ambientMode = ambientMode; d.density = density; d.accent = accent;
        d.ownNick = ownNick; d.nicksHud = nicksHud; d.freecam = freecam; d.fullbright = fullbright;
        d.freecamSpeed = freecamSpeed;
        try {
            Files.writeString(FILE, GSON.toJson(d));
        } catch (Exception ignored) {
        }
    }
}
