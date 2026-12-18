package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.entity.Entity;
import net.minecraft.particle.ParticleEffect;
import net.minecraft.particle.ParticleTypes;
import net.minecraft.util.hit.EntityHitResult;
import net.minecraft.util.math.Vec3d;

import java.util.concurrent.ThreadLocalRandom;

/** Красивые частицы вокруг игрока, следы при ходьбе и эффект при ударе (только на клиенте). */
final class Ambient {
    private static boolean wasAttack;

    private Ambient() {}

    static void tick(MinecraftClient mc) {
        if (mc.world == null || mc.player == null || mc.isPaused() || !Config.enabled) return;
        ThreadLocalRandom r = ThreadLocalRandom.current();

        if (Config.ambient) {
            ParticleEffect type = switch (Config.ambientMode) {
                case 1 -> ParticleTypes.CHERRY_LEAVES;
                case 2 -> ParticleTypes.SNOWFLAKE;
                case 3 -> ParticleTypes.GLOW;
                default -> ParticleTypes.END_ROD;
            };
            double fall = (Config.ambientMode == 1 || Config.ambientMode == 2) ? -0.02 : 0.004;
            for (int i = 0; i < Config.density; i++) {
                if (r.nextFloat() > 0.6f) continue;
                double x = mc.player.getX() + (r.nextDouble() - 0.5) * 28;
                double z = mc.player.getZ() + (r.nextDouble() - 0.5) * 28;
                double y = mc.player.getY() + r.nextDouble() * 9 - 1;
                mc.particleManager.addParticle(type, x, y, z, (r.nextDouble() - 0.5) * 0.02, fall, (r.nextDouble() - 0.5) * 0.02);
            }
        }

        if (Config.trail) {
            Vec3d v = mc.player.getVelocity();
            if (v.horizontalLengthSquared() > 0.003 && mc.player.isOnGround()) {
                mc.particleManager.addParticle(ParticleTypes.END_ROD, mc.player.getX(), mc.player.getY() + 0.1, mc.player.getZ(), 0, 0.01, 0);
            }
        }

        boolean attack = mc.options.attackKey.isPressed();
        if (Config.hit && attack && !wasAttack && mc.currentScreen == null && mc.crosshairTarget instanceof EntityHitResult hit) {
            Entity e = hit.getEntity();
            for (int i = 0; i < 14; i++) {
                mc.particleManager.addParticle(ParticleTypes.WITCH,
                        e.getX() + (r.nextDouble() - 0.5) * e.getWidth(),
                        e.getY() + e.getHeight() * (0.3 + r.nextDouble() * 0.6),
                        e.getZ() + (r.nextDouble() - 0.5) * e.getWidth(),
                        (r.nextDouble() - 0.5) * 0.2, r.nextDouble() * 0.15, (r.nextDouble() - 0.5) * 0.2);
            }
        }
        wasAttack = attack;
    }
}
