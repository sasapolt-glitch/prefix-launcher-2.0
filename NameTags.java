package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.entity.Entity;

/**
 * Ники над игроками. На время проверки hasLabel (рисовать ли ник) мы подменяем состояние игры:
 *  - при скрытом интерфейсе (F1) временно «показываем» его, и ники остаются;
 *  - для себя временно убираем «камеру», и свой ник рисуется как у других.
 * После проверки всё возвращается назад (NameTagMixin вызывает begin и end).
 */
public final class NameTags {
    private static final org.slf4j.Logger LOG = org.slf4j.LoggerFactory.getLogger("PrefixVisuals");

    public static int hits;
    private static boolean hudRestore;
    private static boolean cameraRestore;
    private static Entity savedCamera;
    private static int thirdPersonTicks;
    private static boolean reported;

    private NameTags() {}

    public static void begin(Entity entity) {
        if (hits++ == 0) LOG.info("[Prefix Visuals] хук ников подключён");
        hudRestore = false;
        cameraRestore = false;
        if (!Config.enabled) return;
        MinecraftClient mc = MinecraftClient.getInstance();
        if (mc == null || mc.options == null) return;

        if (Config.nicksHud && mc.options.hudHidden) {
            mc.options.hudHidden = false;
            hudRestore = true;
        }
        if (Config.ownNick && entity != null && mc.player != null && entity == mc.player && mc.cameraEntity == mc.player
                && (Freecam.active || !mc.options.getPerspective().isFirstPerson())) {
            savedCamera = mc.cameraEntity;
            mc.cameraEntity = null;
            cameraRestore = true;
        }
    }

    public static void end() {
        MinecraftClient mc = MinecraftClient.getInstance();
        if (hudRestore) {
            hudRestore = false;
            if (mc != null && mc.options != null) mc.options.hudHidden = true;
        }
        if (cameraRestore) {
            cameraRestore = false;
            if (mc != null) mc.cameraEntity = savedCamera;
            savedCamera = null;
        }
    }

    /** Самопроверка: от 3-го лица модель игрока рисуется, значит хук должен был сработать. */
    public static void tick(MinecraftClient mc) {
        if (mc.player == null || mc.world == null || mc.options == null) {
            thirdPersonTicks = 0;
            return;
        }
        if (hits > 0 || reported || !Config.enabled || !Config.ownNick) return;
        if (Freecam.active || !mc.options.getPerspective().isFirstPerson()) {
            if (++thirdPersonTicks == 80) {
                reported = true;
                LOG.warn("[Prefix Visuals] хук ников не сработал: миксин не подключился");
                Toasts.push("Prefix Visuals", "Ники: хук не сработал, см. logs/latest.log");
            }
        } else {
            thirdPersonTicks = 0;
        }
    }
}
