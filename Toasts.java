package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.font.TextRenderer;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.text.Text;
import net.minecraft.util.Formatting;

import java.util.ArrayList;
import java.util.Iterator;
import java.util.List;

/** Уведомления в углу экрана: выезжают справа и плавно исчезают. */
final class Toasts {
    private record Toast(String line1, String line2, long start) {}

    private static final List<Toast> LIST = new ArrayList<>();

    private Toasts() {}

    static void push(String line1, String line2) {
        LIST.add(new Toast(line1, line2, System.nanoTime()));
        if (LIST.size() > 3) LIST.remove(0);
    }

    static void render(DrawContext ctx, MinecraftClient mc) {
        TextRenderer tr = mc.textRenderer;
        int w = ctx.getScaledWindowWidth();
        int accent = Config.accent;
        long now = System.nanoTime();
        int y = 8;

        Iterator<Toast> it = LIST.iterator();
        while (it.hasNext()) {
            Toast t = it.next();
            float age = (now - t.start()) / 1e9f;
            float life = 3.8f;
            if (age > life) { it.remove(); continue; }

            float in = Math.min(1f, age / 0.35f);
            in = 1f - (1f - in) * (1f - in) * (1f - in);
            float out = age > life - 0.4f ? (life - age) / 0.4f : 1f;
            float a = in * out;

            int pw = Math.max(tr.getWidth(t.line1()), tr.getWidth(t.line2())) + 58;
            int ph = 40;
            int x = w - pw - 8 + (int) ((1f - in) * (pw + 20));

            Gfx.rect(ctx, x - 1, y - 1, pw + 2, ph + 2, 6, Gfx.alpha(accent, 0.6f * a));
            Gfx.rect(ctx, x, y, pw, ph, 5, Gfx.alpha(0x0E0818, 0.92f * a));

            Gfx.rect(ctx, x + 8, y + 8, 24, 24, 6, Gfx.alpha(accent, 0.9f * a));
            ctx.drawText(tr, "P", x + 17, y + 16, Gfx.alpha(0xFFFFFF, a), false);

            Text logo = Text.literal("PREFIX").formatted(Formatting.BOLD, Formatting.ITALIC);
            ctx.drawText(tr, logo, x + 40, y + 6, Gfx.alpha(Gfx.mix(accent, 0xFFFFFF, 0.35f), a), true);
            ctx.drawText(tr, t.line1(), x + 40, y + 17, Gfx.alpha(0xFFFFFF, a), false);
            ctx.drawText(tr, t.line2(), x + 40, y + 27, Gfx.alpha(0xA7F3D0, a), false);
            y += ph + 6;
        }
    }
}
