package com.prefix.visuals;

import com.google.gson.Gson;
import com.google.gson.GsonBuilder;
import net.fabricmc.loader.api.FabricLoader;

import java.nio.file.Files;
import java.nio.file.Path;

public final class Config {
    public static boolean hud = true, keys = true, glow = true, bars = false, ambient = true, trail = false, zoom = true;
    public static int ambientMode = 0, density = 4, accent = 0xA855F7;

    private static final Gson GSON = new GsonBuilder().setPrettyPrinting().create();
    private static final Path FILE = FabricLoader.getInstance().getConfigDir().resolve("prefix-visuals.json");

    private static class Data {
        boolean hud = true, keys = true, glow = true, bars = false, ambient = true, trail = false, zoom = true;
        int ambientMode = 0, density = 4, accent = 0xA855F7;
    }

    private Config() {}

    public static void load() {
        try {
            if (!Files.exists(FILE)) return;
            Data d = GSON.fromJson(Files.readString(FILE), Data.class);
            if (d == null) return;
            hud = d.hud; keys = d.keys; glow = d.glow; bars = d.bars;
            ambient = d.ambient; trail = d.trail; zoom = d.zoom;
            ambientMode = Math.max(0, Math.min(3, d.ambientMode));
            density = Math.max(1, Math.min(10, d.density));
            accent = d.accent & 0xFFFFFF;
        } catch (Exception ignored) {
        }
    }

    public static void save() {
        Data d = new Data();
        d.hud = hud; d.keys = keys; d.glow = glow; d.bars = bars;
        d.ambient = ambient; d.trail = trail; d.zoom = zoom;
        d.ambientMode = ambientMode; d.density = density; d.accent = accent;
        try {
            Files.writeString(FILE, GSON.toJson(d));
        } catch (Exception ignored) {
        }
    }
}
