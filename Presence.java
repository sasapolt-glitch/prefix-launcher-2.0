package com.prefix.visuals;

import com.google.gson.JsonNull;
import com.google.gson.JsonObject;
import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.client.MinecraftClient;
import net.minecraft.client.network.ServerInfo;
import net.minecraft.server.integrated.IntegratedServer;

import java.nio.file.Files;
import java.nio.file.Path;

/** Раз в ~5 секунд пишет prefix_presence.json: на каком сервере игрок сейчас. Лаунчер передаёт это друзьям. */
final class Presence {
    private static final Path FILE = FabricLoader.getInstance().getGameDir().resolve("prefix_presence.json");
    private static int timer;

    private Presence() {}

    private static int lastLan;
    private static boolean forcedOffline;

    /** Если хост разрешил, отключаем проверку ников Mojang для открытого мира; выключили настройку: возвращаем как было. */
    private static void applyAuthMode(IntegratedServer srv, boolean lanOpen) {
        if (srv == null) {
            forcedOffline = false;
            return;
        }
        boolean want = lanOpen && Friends.offlineModeWanted();
        if (want && srv.isOnlineMode()) {
            srv.setOnlineMode(false);
            forcedOffline = true;
        } else if (!want && forcedOffline) {
            srv.setOnlineMode(true);
            forcedOffline = false;
        }
    }

    /** Порт, на котором мир открыт для сети (Esc → «Открыть для сети»), или 0. */
    private static int lanPort(MinecraftClient mc) {
        IntegratedServer srv = mc.getServer();
        if (srv != null && srv.isRemote()) return srv.getServerPort();
        return 0;
    }

    static void tick(MinecraftClient mc) {
        int lan = lanPort(mc);
        applyAuthMode(mc.getServer(), lan > 0);
        boolean changed = lan != lastLan;   // открыли или закрыли мир для сети: сообщаем сразу
        lastLan = lan;
        if (!changed && ++timer < 100) return;
        timer = 0;
        String server = null;
        if (mc.world != null && !mc.isInSingleplayer()) {
            ServerInfo info = mc.getCurrentServerEntry();
            if (info != null && info.address != null && !info.address.isBlank()) server = info.address;
        }
        JsonObject o = new JsonObject();
        if (server != null) o.addProperty("server", server);
        else o.add("server", JsonNull.INSTANCE);
        o.addProperty("inWorld", mc.world != null);
        o.addProperty("lanPort", lan);
        try {
            Files.writeString(FILE, o.toString());
        } catch (Exception ignored) {
        }
    }
}
