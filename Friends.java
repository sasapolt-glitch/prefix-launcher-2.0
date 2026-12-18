package com.prefix.visuals;

import com.google.gson.JsonElement;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;
import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.text.MutableText;
import net.minecraft.text.Text;

import java.nio.file.Files;
import java.nio.file.Path;
import java.util.HashSet;
import java.util.Locale;
import java.util.Set;

/**
 * Друзья из лаунчера. Лаунчер кладёт список ников в prefix_friends.json (папка игры),
 * мод перечитывает файл, когда он меняется, и красит ники друзей в фиолетовый с иконкой.
 */
public final class Friends {
    public static final int COLOR = 0xB57CFF;
    public static final String ICON = "\u2726 "; // ✦

    private static final Path FILE = FabricLoader.getInstance().getGameDir().resolve("prefix_friends.json");
    private static volatile Set<String> names = Set.of();
    private static volatile boolean offlineMode;
    private static long lastCheck;
    private static long lastModified = -1;

    private Friends() {}

    public static boolean isFriend(String name) {
        if (name == null) return false;
        reloadIfNeeded();
        return names.contains(name.toLowerCase(Locale.ROOT));
    }

    /** Есть ли среди слов строки ник друга (строка вкладки игроков может содержать префикс команды). */
    public static boolean containsFriend(String text) {
        if (text == null || text.isEmpty()) return false;
        reloadIfNeeded();
        if (names.isEmpty()) return false;
        for (String token : text.split("[^A-Za-z0-9_]+")) {
            if (!token.isEmpty() && names.contains(token.toLowerCase(Locale.ROOT))) return true;
        }
        return false;
    }

    /** Хост разрешил заходить друзьям без Microsoft-аккаунта. */
    public static boolean offlineModeWanted() {
        reloadIfNeeded();
        return offlineMode;
    }

    public static boolean isDecorated(Text t) {
        return t != null && t.getString().startsWith(ICON);
    }

    /** Иконка друга и фиолетовый цвет ника. */
    public static Text decorate(Text original) {
        if (isDecorated(original)) return original;
        MutableText icon = Text.literal(ICON).styled(s -> s.withColor(COLOR));
        MutableText name = original.copy().styled(s -> s.withColor(COLOR));
        return icon.append(name);
    }

    private static void reloadIfNeeded() {
        long now = System.currentTimeMillis();
        if (now - lastCheck < 3000) return;
        lastCheck = now;
        try {
            if (!Files.exists(FILE)) {
                names = Set.of();
                offlineMode = false;
                lastModified = -1;
                return;
            }
            long m = Files.getLastModifiedTime(FILE).toMillis();
            if (m == lastModified) return;
            lastModified = m;
            JsonObject o = JsonParser.parseString(Files.readString(FILE)).getAsJsonObject();
            Set<String> s = new HashSet<>();
            for (JsonElement e : o.getAsJsonArray("names")) s.add(e.getAsString().toLowerCase(Locale.ROOT));
            names = s;
            offlineMode = o.has("offlineMode") && o.get("offlineMode").getAsBoolean();
        } catch (Exception ignored) {
        }
    }
}
