package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;

/** Плавный зум на клавишу C (меняет поле зрения и потом возвращает обратно). */
final class Zoom {
    private static int base = -1;

    private Zoom() {}

    static void frame(MinecraftClient mc) {
        boolean active = Config.zoom && PrefixVisuals.zoomKey != null
                && PrefixVisuals.zoomKey.isPressed() && mc.currentScreen == null;
        float cur = Anim.to("zoom", active ? 3.5f : 1f, 9f);

        if (!active && cur < 1.02f) {
            if (base != -1) {
                mc.options.getFov().setValue(base);
                base = -1;
            }
            return;
        }
        if (base == -1) base = mc.options.getFov().getValue();
        int fov = Math.max(30, Math.round(base / cur));
        if (fov != mc.options.getFov().getValue()) mc.options.getFov().setValue(fov);
    }
}
