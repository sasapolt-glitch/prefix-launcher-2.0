package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.particle.ParticleEffect;
import net.minecraft.particle.ParticleTypes;
import net.minecraft.util.math.Vec3d;

import java.util.concurrent.ThreadLocalRandom;

/** Красивые частицы вокруг игрока и следы при ходьбе (только на клиенте). */
final class Ambient {
    private Ambient() {}

    static void tick(MinecraftClient mc) {
        if (mc.world == null || mc.player == null || mc.isPaused()) return;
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
                mc.world.addParticle(type, x, y, z, (r.nextDouble() - 0.5) * 0.02, fall, (r.nextDouble() - 0.5) * 0.02);
            }
        }

        if (Config.trail) {
            Vec3d v = mc.player.getVelocity();
            if (v.horizontalLengthSquared() > 0.003 && mc.player.isOnGround()) {
                mc.world.addParticle(ParticleTypes.END_ROD, mc.player.getX(), mc.player.getY() + 0.1, mc.player.getZ(), 0, 0.01, 0);
            }
        }
    }
}
