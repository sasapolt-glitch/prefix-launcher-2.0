package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.render.RenderTickCounter;

/** Всё, что рисуется поверх игры: информация, клавиши, свечение экрана, кино-полосы. */
final class VisualsHud {
    private VisualsHud() {}

    static void render(DrawContext ctx, RenderTickCounter tick) {
        MinecraftClient mc = MinecraftClient.getInstance();
        if (mc.player == null || mc.world == null) return;

        Zoom.frame(mc);
        if (mc.options.hudHidden) return;

        int w = ctx.getScaledWindowWidth();
        int h = ctx.getScaledWindowHeight();
        int accent = Config.accent;

        float glow = Anim.to("glow", Config.glow ? 1f : 0f, 4f);
        if (glow > 0.02f) drawGlow(ctx, w, h, glow, accent);

        float bars = Anim.to("bars", Config.bars ? 1f : 0f, 4f);
        if (bars > 0.01f) {
            int bh = (int) (h * 0.11f * bars);
            ctx.fill(0, 0, w, bh, 0xFF000000);
            ctx.fill(0, h - bh, w, h, 0xFF000000);
        }

        float ha = Anim.to("hud", Config.hud ? 1f : 0f, 8f);
        if (ha > 0.02f) drawInfo(ctx, mc, ha, accent);

        float ka = Anim.to("keys", Config.keys ? 1f : 0f, 8f);
        if (ka > 0.02f) drawKeys(ctx, mc, h, ka);
    }

    private static void drawGlow(DrawContext ctx, int w, int h, float glow, int accent) {
        float pulse = 0.65f + 0.35f * (float) Math.sin(System.nanoTime() / 1e9 * 1.3);
        float a = glow * pulse * 0.35f;
        int band = h / 4;
        ctx.fillGradient(0, 0, w, band, Gfx.alpha(accent, a), Gfx.alpha(accent, 0f));
        ctx.fillGradient(0, h - band, w, h, Gfx.alpha(accent, 0f), Gfx.alpha(accent, a));
        int side = 36;
        for (int i = 0; i < side; i++) {
            float f = 1f - i / (float) side;
            int c = Gfx.alpha(accent, a * f * f * 0.8f);
            ctx.fill(i, 0, i + 1, h, c);
            ctx.fill(w - i - 1, 0, w - i, h, c);
        }
    }

    private static void drawInfo(DrawContext ctx, MinecraftClient mc, float a, int accent) {
        long t = mc.world.getTimeOfDay() % 24000L;
        int hh = (int) ((t / 1000 + 6) % 24);
        int mm = (int) ((t % 1000) * 60 / 1000);
        String[] lines = {
                "FPS  " + mc.getCurrentFps(),
                "XYZ  " + mc.player.getBlockX() + "  " + mc.player.getBlockY() + "  " + mc.player.getBlockZ(),
                String.format("Время  %02d:%02d", hh, mm)
        };
        int tw = mc.textRenderer.getWidth("PREFIX");
        for (String s : lines) tw = Math.max(tw, mc.textRenderer.getWidth(s));
        int pw = tw + 22;
        int ph = 18 + lines.length * 11 + 4;
        int x = 8 - (int) ((1f - a) * 30f);
        int y = 8;

        Gfx.rect(ctx, x, y, pw, ph, 4, Gfx.alpha(0x0E0818, 0.7f * a));
        ctx.fill(x + 3, y + 5, x + 5, y + ph - 5, Gfx.alpha(accent, a));
        ctx.drawText(mc.textRenderer, "PREFIX", x + 10, y + 5, Gfx.alpha(Gfx.mix(accent, 0xFFFFFF, 0.35f), a), true);
        for (int i = 0; i < lines.length; i++) {
            ctx.drawText(mc.textRenderer, lines[i], x + 10, y + 17 + i * 11, Gfx.alpha(0xFFFFFF, a), true);
        }
    }

    private static void drawKeys(DrawContext ctx, MinecraftClient mc, int h, float a) {
        int bx = 8 - (int) ((1f - a) * 30f);
        int by = h - 66;
        key(ctx, mc, "W", mc.options.forwardKey.isPressed(), bx + 20, by, 18, a);
        key(ctx, mc, "A", mc.options.leftKey.isPressed(), bx, by + 20, 18, a);
        key(ctx, mc, "S", mc.options.backKey.isPressed(), bx + 20, by + 20, 18, a);
        key(ctx, mc, "D", mc.options.rightKey.isPressed(), bx + 40, by + 20, 18, a);
        key(ctx, mc, "ЛКМ", mc.options.attackKey.isPressed(), bx, by + 40, 29, a);
        key(ctx, mc, "ПКМ", mc.options.useKey.isPressed(), bx + 31, by + 40, 27, a);
    }

    private static void key(DrawContext ctx, MinecraftClient mc, String label, boolean down, int x, int y, int w, float a) {
        float p = Anim.to("key" + label, down ? 1f : 0f, 20f);
        int bg = Gfx.mix(0x16101F, Config.accent, p * 0.85f);
        Gfx.rect(ctx, x, y, w, 18, 4, Gfx.alpha(bg, (0.65f + 0.3f * p) * a));
        int tw = mc.textRenderer.getWidth(label);
        ctx.drawText(mc.textRenderer, label, x + (w - tw) / 2, y + 5, Gfx.alpha(0xFFFFFF, a), false);
    }
}
