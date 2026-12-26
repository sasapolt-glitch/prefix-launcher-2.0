package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.network.ClientPlayerEntity;
import net.minecraft.entity.effect.StatusEffectInstance;
import net.minecraft.entity.effect.StatusEffects;

/** Полная яркость: клиентский эффект ночного зрения без значка и частиц. На сервер ничего не отправляется. */
final class Fullbright {
    private static boolean applied;

    private Fullbright() {}

    static void tick(MinecraftClient mc) {
        ClientPlayerEntity p = mc.player;
        if (p == null) {
            applied = false;
            return;
        }
        boolean want = Config.enabled && Config.fullbright;
        StatusEffectInstance cur = p.getStatusEffect(StatusEffects.NIGHT_VISION);
        if (want) {
            if (cur == null || (cur.getDuration() < 300 && !cur.shouldShowIcon())) {
                p.addStatusEffect(new StatusEffectInstance(StatusEffects.NIGHT_VISION, 1000, 0, false, false, false));
            }
            applied = true;
        } else if (applied) {
            // убираем только свой эффект: без значка и без частиц
            if (cur != null && !cur.shouldShowIcon() && !cur.shouldShowParticles()) p.removeStatusEffect(StatusEffects.NIGHT_VISION);
            applied = false;
        }
    }
}
