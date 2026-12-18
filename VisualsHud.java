package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.font.TextRenderer;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.network.ClientPlayNetworkHandler;
import net.minecraft.client.network.PlayerListEntry;
import net.minecraft.client.render.RenderTickCounter;
import net.minecraft.text.Text;
import net.minecraft.util.Formatting;

/** Всё, что рисуется поверх игры: информация, панель, клавиши и CPS, подсказка, свечение, дымка неба, кино-полосы. */
final class VisualsHud {
    private static boolean joined;
    private static long joinedAt;

    private VisualsHud() {}

    static void render(DrawContext ctx, RenderTickCounter tick) {
        MinecraftClient mc = MinecraftClient.getInstance();
        if (mc.player == null || mc.world == null) { joined = false; return; }

        if (!joined) {
            joined = true;
            joinedAt = System.nanoTime();
            if (Config.enabled && Config.toasts) Toasts.push("Возможности:", "Включены");
        }

        Zoom.frame(mc);
        if (mc.options.hudHidden || !Config.enabled) return;
        Cps.poll(mc);

        int w = ctx.getScaledWindowWidth();
        int h = ctx.getScaledWindowHeight();
        int accent = Config.accent;
        TextRenderer tr = mc.textRenderer;

        // дымка неба: фиолетовое свечение сверху, сильнее, когда смотришь вверх и ночью
        float sky = Anim.to("sky", Config.sky ? 1f : 0f, 4f);
        if (sky > 0.02f) {
            float up = Math.max(0f, Math.min(1f, (20f - mc.player.getPitch()) / 110f));
            long t = mc.world.getTimeOfDay() % 24000L;
            float night = (t > 13000 && t < 23000) ? 1f : 0.45f;
            float a = sky * (0.05f + up * night * 0.4f);
            ctx.fillGradient(0, 0, w, (int) (h * 0.6f), Gfx.alpha(accent, a), Gfx.alpha(accent, 0f));
        }

        float glow = Anim.to("glow", Config.glow ? 1f : 0f, 4f);
        if (glow > 0.02f) drawGlow(ctx, w, h, glow, accent);

        float bars = Anim.to("bars", Config.bars ? 1f : 0f, 4f);
        if (bars > 0.01f) {
            int bh = (int) (h * 0.11f * bars);
            ctx.fill(0, 0, w, bh, 0xFF000000);
            ctx.fill(0, h - bh, w, h, 0xFF000000);
        }

        int ping = 0, online = 1;
        ClientPlayNetworkHandler nh = mc.getNetworkHandler();
        if (nh != null) {
            online = nh.getPlayerList().size();
            PlayerListEntry me = nh.getPlayerListEntry(mc.player.getUuid());
            if (me != null) ping = me.getLatency();
        }

        float ha = Anim.to("hud", Config.hud ? 1f : 0f, 8f);
        if (ha > 0.02f) drawInfo(ctx, tr, ha, ping, online);

        float pa = Anim.to("panel", Config.panel ? 1f : 0f, 8f);
        if (pa > 0.02f) drawPanel(ctx, mc, tr, w, h, pa, ping, online);

        float ka = Anim.to("keys", Config.keys ? 1f : 0f, 8f);
        if (ka > 0.02f) drawKeys(ctx, tr, h, ka);

        if (Config.hint) {
            float age = (System.nanoTime() - joinedAt) / 1e9f;
            if (age < 9f) drawHint(ctx, tr, w, h, Math.min(1f, age / 0.5f) * Math.min(1f, (9f - age) / 0.6f));
        }

        if (Config.toasts) Toasts.render(ctx, mc);
    }

    private static int light() { return Gfx.mix(Config.accent, 0xFFFFFF, 0.35f); }

    private static void label(DrawContext ctx, TextRenderer tr, int x, int y, String label, String value, float a) {
        ctx.drawText(tr, label, x, y, Gfx.alpha(light(), a), true);
        ctx.drawText(tr, value, x + tr.getWidth(label), y, Gfx.alpha(0xFFFFFF, a), true);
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

    private static void drawInfo(DrawContext ctx, TextRenderer tr, float a, int ping, int online) {
        int x = 8 - (int) ((1f - a) * 30f);
        int y = 6;
        Text logo = Text.literal("PREFIX").formatted(Formatting.BOLD, Formatting.ITALIC);
        ctx.drawText(tr, logo, x, y, Gfx.alpha(light(), a), true);
        ctx.drawText(tr, "1.0.0", x + tr.getWidth(logo) + 6, y, Gfx.alpha(0x9A8FB5, a), true);
        label(ctx, tr, x, y + 14, "FPS: ", String.valueOf(MinecraftClient.getInstance().getCurrentFps()), a);
        label(ctx, tr, x, y + 25, "Ping: ", ping + "ms", a);
        label(ctx, tr, x, y + 36, "Online: ", String.valueOf(online), a);
    }

    private static void drawPanel(DrawContext ctx, MinecraftClient mc, TextRenderer tr, int w, int h, float a, int ping, int online) {
        long t = mc.world.getTimeOfDay() % 24000L;
        int hh = (int) ((t / 1000 + 6) % 24);
        int mm = (int) ((t % 1000) * 60 / 1000);
        String path = mc.world.getRegistryKey().getValue().getPath();
        String dim = switch (path) {
            case "overworld" -> "Верхний мир";
            case "the_nether" -> "Незер";
            case "the_end" -> "Энд";
            default -> path;
        };
        String[] labels = {"Ник: ", "Пинг: ", "Онлайн: ", "XYZ: ", "Мир: ", "Время: "};
        String[] values = {
                mc.player.getName().getString(), ping + " мс", String.valueOf(online),
                mc.player.getBlockX() + " " + mc.player.getBlockY() + " " + mc.player.getBlockZ(),
                dim, String.format("%02d:%02d", hh, mm)
        };
        int tw = tr.getWidth("PREFIX") + 10;
        for (int i = 0; i < labels.length; i++) tw = Math.max(tw, tr.getWidth(labels[i] + values[i]));
        int pw = tw + 26;
        int ph = 30 + labels.length * 12;
        int x = w - pw - 8 + (int) ((1f - a) * (pw + 20));
        int y = Math.max(40, h / 4 - 10);

        Gfx.rect(ctx, x - 1, y - 1, pw + 2, ph + 2, 6, Gfx.alpha(Config.accent, 0.45f * a));
        Gfx.rect(ctx, x, y, pw, ph, 5, Gfx.alpha(0x0E0818, 0.85f * a));
        Text logo = Text.literal("PREFIX").formatted(Formatting.BOLD, Formatting.ITALIC);
        ctx.drawText(tr, logo, x + pw - 10 - tr.getWidth(logo), y + 6, Gfx.alpha(light(), a), true);
        ctx.drawText(tr, "Профиль", x + 10, y + 6, Gfx.alpha(0xFFFFFF, a), false);
        ctx.fill(x + 8, y + 18, x + pw - 8, y + 19, Gfx.alpha(Config.accent, 0.5f * a));
        for (int i = 0; i < labels.length; i++) {
            int yy = y + 24 + i * 12;
            ctx.fill(x + 8, yy + 1, x + 10, yy + 8, Gfx.alpha(Config.accent, a));
            label(ctx, tr, x + 15, yy, labels[i], values[i], a);
        }
    }

    private static void drawKeys(DrawContext ctx, TextRenderer tr, int h, float a) {
        int bx = 8 - (int) ((1f - a) * 30f);
        int by = h - 88;
        MinecraftClient mc = MinecraftClient.getInstance();
        key(ctx, tr, "W", mc.options.forwardKey.isPressed(), bx + 20, by, 18, a);
        key(ctx, tr, "A", mc.options.leftKey.isPressed(), bx, by + 20, 18, a);
        key(ctx, tr, "S", mc.options.backKey.isPressed(), bx + 20, by + 20, 18, a);
        key(ctx, tr, "D", mc.options.rightKey.isPressed(), bx + 40, by + 20, 18, a);
        key(ctx, tr, "ЛКМ", mc.options.attackKey.isPressed(), bx, by + 40, 29, a);
        key(ctx, tr, "ПКМ", mc.options.useKey.isPressed(), bx + 31, by + 40, 27, a);
        key(ctx, tr, Cps.left() + " CPS", false, bx, by + 60, 58, a);
    }

    private static void key(DrawContext ctx, TextRenderer tr, String label, boolean down, int x, int y, int w, float a) {
        float p = Anim.to("key" + label.charAt(0) + w, down ? 1f : 0f, 20f);
        int bg = Gfx.mix(0x16101F, Config.accent, p * 0.85f);
        Gfx.rect(ctx, x, y, w, 18, 4, Gfx.alpha(bg, (0.65f + 0.3f * p) * a));
        int tw = tr.getWidth(label);
        ctx.drawText(tr, label, x + (w - tw) / 2, y + 5, Gfx.alpha(0xFFFFFF, a), false);
    }

    private static void drawHint(DrawContext ctx, TextRenderer tr, int w, int h, float a) {
        String text = "Открыть меню визуалов";
        int pw = 40 + tr.getWidth(text) + 18;
        int x = w - pw - 8 + (int) ((1f - a) * 30f);
        int y = h - 70;
        Gfx.rect(ctx, x - 1, y - 1, pw + 2, 30, 6, Gfx.alpha(Config.accent, 0.45f * a));
        Gfx.rect(ctx, x, y, pw, 28, 5, Gfx.alpha(0x0E0818, 0.85f * a));
        Gfx.rect(ctx, x + 6, y + 6, 34, 16, 4, Gfx.alpha(Config.accent, 0.9f * a));
        ctx.drawText(tr, "RShift", x + 6 + (34 - tr.getWidth("RShift")) / 2, y + 10, Gfx.alpha(0xFFFFFF, a), false);
        ctx.drawText(tr, text, x + 46, y + 10, Gfx.alpha(0xE9E5F5, a), false);
    }
}
