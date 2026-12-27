package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.input.Input;
import net.minecraft.client.network.ClientPlayerEntity;
import net.minecraft.client.option.GameOptions;
import net.minecraft.client.option.Perspective;
import net.minecraft.client.render.Camera;
import net.minecraft.util.math.Vec3d;

/**
 * Свободная камера. Игрок стоит на месте (его управление «отключается» пустым Input),
 * а камера летает по клавишам движения. Сама камера переносится в CameraMixin.
 */
public final class Freecam {
    private static final org.slf4j.Logger LOG = org.slf4j.LoggerFactory.getLogger("PrefixVisuals");

    public static boolean active;
    /** Ставится в CameraMixin: если после включения камеры остаётся false, миксин не подключился. */
    public static boolean cameraHooked;
    private static int activeTicks;
    public static double x, y, z, prevX, prevY, prevZ;

    private static ClientPlayerEntity owner;
    private static Input savedInput;
    private static Perspective savedPerspective;

    private Freecam() {}

    public static void toggle(MinecraftClient mc) {
        if (active) {
            disable(mc);
        } else if (Config.enabled && Config.freecam) {
            enable(mc);
        }
    }

    private static void enable(MinecraftClient mc) {
        ClientPlayerEntity p = mc.player;
        if (p == null || mc.world == null || active) return;
        Vec3d pos = mc.gameRenderer.getCamera().getPos();
        x = prevX = pos.x;
        y = prevY = pos.y;
        z = prevZ = pos.z;
        owner = p;
        savedInput = p.input;
        p.input = new Input();
        savedPerspective = mc.options.getPerspective();
        mc.options.setPerspective(Perspective.THIRD_PERSON_BACK);
        active = true;
        activeTicks = 0;
        Toasts.push("Свободная камера", "WASD, Пробел, Shift. Выключить: V");
    }

    public static void disable(MinecraftClient mc) {
        if (!active) return;
        active = false;
        if (mc.player != null && mc.player == owner && savedInput != null) mc.player.input = savedInput;
        if (mc.options != null && savedPerspective != null) mc.options.setPerspective(savedPerspective);
        owner = null;
        savedInput = null;
        savedPerspective = null;
    }

    /** В начале тика: пока камера летает, игрок не должен бить и ставить блоки. */
    public static void preTick(MinecraftClient mc) {
        if (!active || mc.currentScreen != null) return;
        GameOptions o = mc.options;
        while (o.attackKey.wasPressed()) { }
        while (o.useKey.wasPressed()) { }
        o.attackKey.setPressed(false);
        o.useKey.setPressed(false);
    }

    /** В конце тика: двигаем камеру. */
    public static void tick(MinecraftClient mc) {
        if (!active) return;
        ClientPlayerEntity p = mc.player;
        if (p == null || mc.world == null || p != owner || p.isDead() || !Config.enabled || !Config.freecam) {
            disable(mc);
            return;
        }
        if (p.hurtTime > 0) { // игрока бьют: возвращаемся
            disable(mc);
            Toasts.push("Свободная камера", "Выключена: тебя ударили");
            return;
        }

        if (++activeTicks == 20 && !cameraHooked) {
            LOG.warn("[Prefix Visuals] хук камеры не сработал: миксин не подключился");
            Toasts.push("Свободная камера", "Хук камеры не сработал, см. logs/latest.log");
        }

        prevX = x;
        prevY = y;
        prevZ = z;
        if (mc.currentScreen != null) return;

        Camera cam = mc.gameRenderer.getCamera();
        double yaw = Math.toRadians(cam.getYaw());
        double pitch = Math.toRadians(cam.getPitch());
        double fx = -Math.sin(yaw) * Math.cos(pitch);
        double fy = -Math.sin(pitch);
        double fz = Math.cos(yaw) * Math.cos(pitch);
        double rx = -Math.cos(yaw);
        double rz = -Math.sin(yaw);

        GameOptions o = mc.options;
        double s = 0.1 + 0.12 * Config.freecamSpeed;
        if (o.sprintKey.isPressed()) s *= 2.5;

        if (o.forwardKey.isPressed()) { x += fx * s; y += fy * s; z += fz * s; }
        if (o.backKey.isPressed()) { x -= fx * s; y -= fy * s; z -= fz * s; }
        if (o.rightKey.isPressed()) { x += rx * s; z += rz * s; }
        if (o.leftKey.isPressed()) { x -= rx * s; z -= rz * s; }
        if (o.jumpKey.isPressed()) y += s;
        if (o.sneakKey.isPressed()) y -= s;
    }
}
