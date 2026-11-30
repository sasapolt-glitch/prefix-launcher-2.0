package com.prefix.visuals;

import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.screen.Screen;
import net.minecraft.client.util.math.MatrixStack;
import net.minecraft.text.Text;
import org.lwjgl.glfw.GLFW;

/** Меню Prefix Visuals (правый Shift). Всё нарисовано вручную, с анимациями. */
public class MenuScreen extends Screen {
    private static final int PW = 400, PH = 210;
    private static final String[] LABELS = {"Информация", "Клавиши", "Свечение экрана", "Кино-полосы", "Частицы вокруг", "Следы", "Зум (клавиша C)"};
    private static final String[] MODES = {"Искры", "Лепестки", "Снег", "Свечение"};
    private static final int[] COLORS = {0xA855F7, 0x3B82F6, 0xEC4899, 0x22C55E, 0xF59E0B, 0xEF4444, 0x06B6D4, 0xFFFFFF};

    private final long opened = System.nanoTime();
    private boolean dragging;

    public MenuScreen() {
        super(Text.literal("Prefix Visuals"));
    }

    @Override
    public boolean shouldPause() {
        return false;
    }

    private float scale() {
        return Math.min(1f, Math.min((height - 16f) / PH, (width - 16f) / PW));
    }

    private double lx(double mx) {
        return (mx - width / 2.0) / scale() + PW / 2.0;
    }

    private double ly(double my) {
        return (my - height / 2.0) / scale() + PH / 2.0;
    }

    private static boolean in(double x, double y, int rx, int ry, int rw, int rh) {
        return x >= rx && x < rx + rw && y >= ry && y < ry + rh;
    }

    private static boolean get(int i) {
        return switch (i) {
            case 0 -> Config.hud;
            case 1 -> Config.keys;
            case 2 -> Config.glow;
            case 3 -> Config.bars;
            case 4 -> Config.ambient;
            case 5 -> Config.trail;
            default -> Config.zoom;
        };
    }

    private static void toggle(int i) {
        switch (i) {
            case 0 -> Config.hud = !Config.hud;
            case 1 -> Config.keys = !Config.keys;
            case 2 -> Config.glow = !Config.glow;
            case 3 -> Config.bars = !Config.bars;
            case 4 -> Config.ambient = !Config.ambient;
            case 5 -> Config.trail = !Config.trail;
            default -> Config.zoom = !Config.zoom;
        }
        Config.save();
    }

    @Override
    public void render(DrawContext ctx, int mouseX, int mouseY, float delta) {
        float t = Math.min(1f, (System.nanoTime() - opened) / 280_000_000f);
        float e = 1f - (1f - t) * (1f - t) * (1f - t);
        int accent = Config.accent;

        ctx.fill(0, 0, width, height, Gfx.alpha(0x05020C, 0.55f * e));

        float s = scale();
        double mx = lx(mouseX), my = ly(mouseY);
        MatrixStack m = ctx.getMatrices();
        m.push();
        m.translate(width / 2f, height / 2f, 0f);
        float sc = s * (0.9f + 0.1f * e);
        m.scale(sc, sc, 1f);
        m.translate(-PW / 2f, -PH / 2f, 0f);

        // рамка и фон
        Gfx.rect(ctx, -1, -1, PW + 2, PH + 2, 9, Gfx.alpha(accent, 0.55f * e));
        Gfx.rect(ctx, 0, 0, PW, PH, 8, Gfx.alpha(0x0E0818, 0.95f * e));

        // заголовок
        m.push();
        m.translate(16f, 10f, 0f);
        m.scale(1.6f, 1.6f, 1f);
        ctx.drawText(textRenderer, "PREFIX", 0, 0, Gfx.alpha(Gfx.mix(accent, 0xFFFFFF, 0.3f), e), true);
        m.pop();
        ctx.drawText(textRenderer, "Visuals", 16 + (int) (textRenderer.getWidth("PREFIX") * 1.6f) + 6, 17, Gfx.alpha(0xFFFFFF, 0.8f * e), true);
        String hint = "Right Shift — закрыть";
        ctx.drawText(textRenderer, hint, PW - 16 - textRenderer.getWidth(hint), 17, Gfx.alpha(0x9A8FB5, e), false);

        // линия с бегущим бликом
        ctx.fill(16, 32, PW - 16, 33, Gfx.alpha(0x2A2040, e));
        int sx = 16 + (int) (((System.nanoTime() / 1e9f) * 0.35f % 1f) * (PW - 32 - 60));
        for (int i = 0; i < 60; i++) {
            float f = 1f - Math.abs(i - 30) / 30f;
            ctx.fill(sx + i, 32, sx + i + 1, 33, Gfx.alpha(accent, f * e));
        }

        // модули
        for (int i = 0; i < 8; i++) {
            int x = 16 + (i % 2) * 190;
            int y = 40 + (i / 2) * 24;
            boolean hov = in(mx, my, x, y, 178, 20);
            float hv = Anim.to("mh" + i, hov ? 1f : 0f, 14f);
            Gfx.rect(ctx, x, y, 178, 20, 5, Gfx.alpha(Gfx.mix(0x1A1326, 0x2E2245, hv), e));
            if (i < 7) {
                ctx.drawText(textRenderer, LABELS[i], x + 8, y + 6, Gfx.alpha(0xE9E5F5, e), false);
                float on = Anim.to("m" + i, get(i) ? 1f : 0f, 14f);
                int px = x + 178 - 34, py = y + 4;
                Gfx.rect(ctx, px, py, 26, 12, 6, Gfx.alpha(Gfx.mix(0x3A3050, accent, on), e));
                Gfx.rect(ctx, px + 2 + (int) (on * 14), py + 2, 8, 8, 4, Gfx.alpha(0xFFFFFF, e));
            } else {
                ctx.drawText(textRenderer, "Частицы: " + MODES[Config.ambientMode], x + 8, y + 6, Gfx.alpha(Gfx.mix(accent, 0xFFFFFF, 0.3f), e), false);
            }
        }

        // плотность частиц
        ctx.drawText(textRenderer, "Плотность частиц: " + Config.density, 16, 140, Gfx.alpha(0xE9E5F5, e), false);
        float dt = (Config.density - 1) / 9f;
        Gfx.rect(ctx, 16, 154, 368, 5, 2, Gfx.alpha(0x2A2040, e));
        Gfx.rect(ctx, 16, 154, Math.max(4, (int) (368 * dt)), 5, 2, Gfx.alpha(accent, e));
        Gfx.rect(ctx, 16 + (int) (368 * dt) - 4, 151, 8, 11, 3, Gfx.alpha(0xFFFFFF, e));

        // цвет акцента
        for (int i = 0; i < COLORS.length; i++) {
            int x = 16 + i * 26, y = 172;
            boolean sel = (COLORS[i] & 0xFFFFFF) == (accent & 0xFFFFFF);
            float sv = Anim.to("sw" + i, sel ? 1f : 0f, 14f);
            if (sv > 0.02f) Gfx.rect(ctx, x - 2, y - 2, 26, 20, 6, Gfx.alpha(0xFFFFFF, sv * e));
            Gfx.rect(ctx, x, y, 22, 16, 4, Gfx.alpha(COLORS[i], e));
        }
        ctx.drawText(textRenderer, "Настройки сохраняются сами", 16, 196, Gfx.alpha(0x6F6585, e), false);

        m.pop();
    }

    @Override
    public boolean mouseClicked(double mouseX, double mouseY, int button) {
        double mx = lx(mouseX), my = ly(mouseY);
        for (int i = 0; i < 8; i++) {
            int x = 16 + (i % 2) * 190, y = 40 + (i / 2) * 24;
            if (in(mx, my, x, y, 178, 20)) {
                if (i < 7) toggle(i);
                else {
                    Config.ambientMode = (Config.ambientMode + 1) % MODES.length;
                    Config.save();
                }
                return true;
            }
        }
        if (in(mx, my, 10, 146, 380, 20)) {
            dragging = true;
            setDensity(mx);
            return true;
        }
        for (int i = 0; i < COLORS.length; i++) {
            if (in(mx, my, 16 + i * 26, 172, 22, 16)) {
                Config.accent = COLORS[i];
                Config.save();
                return true;
            }
        }
        return super.mouseClicked(mouseX, mouseY, button);
    }

    @Override
    public boolean mouseDragged(double mouseX, double mouseY, int button, double deltaX, double deltaY) {
        if (dragging) {
            setDensity(lx(mouseX));
            return true;
        }
        return super.mouseDragged(mouseX, mouseY, button, deltaX, deltaY);
    }

    @Override
    public boolean mouseReleased(double mouseX, double mouseY, int button) {
        if (dragging) {
            dragging = false;
            Config.save();
        }
        return super.mouseReleased(mouseX, mouseY, button);
    }

    private void setDensity(double mx) {
        double t = Math.max(0, Math.min(1, (mx - 16) / 368.0));
        Config.density = 1 + (int) Math.round(t * 9);
    }

    @Override
    public boolean keyPressed(int keyCode, int scanCode, int modifiers) {
        if (keyCode == GLFW.GLFW_KEY_RIGHT_SHIFT) {
            close();
            return true;
        }
        return super.keyPressed(keyCode, scanCode, modifiers);
    }

    @Override
    public void close() {
        Config.save();
        super.close();
    }
}
