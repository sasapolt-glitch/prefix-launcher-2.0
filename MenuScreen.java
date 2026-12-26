package com.prefix.visuals;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.font.TextRenderer;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.screen.Screen;
import net.minecraft.client.util.math.MatrixStack;
import net.minecraft.text.Text;
import net.minecraft.util.Formatting;
import org.lwjgl.glfw.GLFW;

import java.util.ArrayList;
import java.util.List;
import java.util.function.BooleanSupplier;
import java.util.function.DoubleConsumer;
import java.util.function.DoubleSupplier;
import java.util.function.Supplier;

/** Меню Prefix Visuals (правый Shift): боковые вкладки, строки с переключателями, анимации. */
public class MenuScreen extends Screen {
    private static final int PW = 450, PH = 252, SB = 124;
    private static final int RX = SB + 14, RW = PW - SB - 28, RY = 52, RH = 26;
    private static final String[] TABS = {"Визуалы", "HUD", "Интерфейс", "Эффекты", "Прочее", "Камера"};
    private static final String[] SUBS = {"Настрой свой игровой стиль", "Информация на экране", "Элементы интерфейса", "Частицы и эффекты", "Дополнительно", "Камера, ники и яркость"};
    private static final String[] MODES = {"Искры", "Лепестки", "Снег", "Свечение"};
    private static final int[] COLORS = {0xA855F7, 0x3B82F6, 0xEC4899, 0x22C55E, 0xF59E0B, 0xEF4444, 0x06B6D4, 0xFFFFFF};

    private static final int TOGGLE = 0, CYCLE = 1, SLIDER = 2, SWATCH = 3, BUTTON = 4;

    private static final class Row {
        final int kind;
        final String title, sub;
        BooleanSupplier on;
        Runnable action;
        Supplier<String> value;
        DoubleSupplier slider;
        DoubleConsumer setSlider;

        Row(int kind, String title, String sub) { this.kind = kind; this.title = title; this.sub = sub; }
    }

    private static Row toggle(String title, String sub, BooleanSupplier on, Runnable flip) {
        Row r = new Row(TOGGLE, title, sub);
        r.on = on;
        r.action = () -> { flip.run(); Config.save(); };
        return r;
    }

    private static Row cycle(String title, String sub, Supplier<String> value, Runnable next) {
        Row r = new Row(CYCLE, title, sub);
        r.value = value;
        r.action = () -> { next.run(); Config.save(); };
        return r;
    }

    private static Row slider(String title, String sub, DoubleSupplier get, DoubleConsumer set) {
        Row r = new Row(SLIDER, title, sub);
        r.slider = get;
        r.setSlider = set;
        return r;
    }

    private static Row swatch(String title, String sub) { return new Row(SWATCH, title, sub); }

    private static Row button(String title, String sub, String label, Runnable run) {
        Row r = new Row(BUTTON, title, sub);
        r.value = () -> label;
        r.action = run;
        return r;
    }

    private final long opened = System.nanoTime();
    private long tabAt = System.nanoTime();
    private int tab = 0;
    private Row dragRow;

    public MenuScreen() {
        super(Text.literal("Prefix Visuals"));
    }

    @Override
    public boolean shouldPause() {
        return false;
    }

    private List<Row> rows() {
        List<Row> r = new ArrayList<>();
        switch (tab) {
            case 0 -> {
                r.add(toggle("Включить визуалы", "Главный выключатель", () -> Config.enabled, () -> Config.enabled = !Config.enabled));
                r.add(toggle("Кастомный HUD", "Информация в стиле PREFIX", () -> Config.hud, () -> Config.hud = !Config.hud));
                r.add(toggle("Фиолетовые текстуры", "Сердца, броня, прицел (после рестарта)", () -> Config.textures, () -> Config.textures = !Config.textures));
                r.add(toggle("Частицы и эффекты", "Частицы вокруг, следы, удары", () -> Config.ambient, () -> Config.ambient = !Config.ambient));
                r.add(toggle("Фиолетовая дымка неба", "Свечение, когда смотришь вверх", () -> Config.sky, () -> Config.sky = !Config.sky));
                r.add(toggle("Свечение экрана", "Пульсирующие края экрана", () -> Config.glow, () -> Config.glow = !Config.glow));
                r.add(toggle("Уведомления", "Всплывающие сообщения", () -> Config.toasts, () -> Config.toasts = !Config.toasts));
            }
            case 1 -> {
                r.add(toggle("Информация слева", "FPS, ping, онлайн", () -> Config.hud, () -> Config.hud = !Config.hud));
                r.add(toggle("Панель справа", "Ник, координаты, время", () -> Config.panel, () -> Config.panel = !Config.panel));
                r.add(toggle("Клавиши и CPS", "WASD, мышь и клики в секунду", () -> Config.keys, () -> Config.keys = !Config.keys));
                r.add(toggle("Подсказка RShift", "Показывается при входе в мир", () -> Config.hint, () -> Config.hint = !Config.hint));
            }
            case 2 -> {
                r.add(toggle("Свечение экрана", "Пульсирующие края экрана", () -> Config.glow, () -> Config.glow = !Config.glow));
                r.add(toggle("Кино-полосы", "Чёрные полосы сверху и снизу", () -> Config.bars, () -> Config.bars = !Config.bars));
                r.add(toggle("Уведомления", "Всплывающие сообщения", () -> Config.toasts, () -> Config.toasts = !Config.toasts));
                r.add(toggle("Подсказка RShift", "Показывается при входе в мир", () -> Config.hint, () -> Config.hint = !Config.hint));
            }
            case 3 -> {
                r.add(toggle("Частицы вокруг", "Красивые частицы рядом с тобой", () -> Config.ambient, () -> Config.ambient = !Config.ambient));
                r.add(cycle("Вид частиц", "Нажми, чтобы сменить", () -> MODES[Config.ambientMode], () -> Config.ambientMode = (Config.ambientMode + 1) % MODES.length));
                r.add(slider("Плотность частиц", "Сколько частиц появляется",
                        () -> (Config.density - 1) / 9.0, v -> Config.density = 1 + (int) Math.round(Math.max(0, Math.min(1, v)) * 9)));
                r.add(toggle("Следы при ходьбе", "Искры за спиной", () -> Config.trail, () -> Config.trail = !Config.trail));
                r.add(toggle("Эффект при ударе", "Фиолетовые искры по цели", () -> Config.hit, () -> Config.hit = !Config.hit));
                r.add(toggle("Фиолетовая дымка неба", "Свечение, когда смотришь вверх", () -> Config.sky, () -> Config.sky = !Config.sky));
            }
            case 5 -> {
                r.add(toggle("Мой ник в F5", "Свой ник виден от 3-го лица", () -> Config.ownNick, () -> Config.ownNick = !Config.ownNick));
                r.add(toggle("Ники при скрытом HUD", "Ники видны, когда скрыт интерфейс (F1)", () -> Config.nicksHud, () -> Config.nicksHud = !Config.nicksHud));
                r.add(toggle("Свободная камера", "Клавиша V, игрок стоит на месте", () -> Config.freecam, () -> Config.freecam = !Config.freecam));
                r.add(slider("Скорость камеры", "Как быстро летает камера",
                        () -> (Config.freecamSpeed - 1) / 9.0, v -> Config.freecamSpeed = 1 + (int) Math.round(Math.max(0, Math.min(1, v)) * 9)));
                Row cam = button("Камера сейчас", "Закроет меню и включит камеру", "Вкл", () -> {
                    MinecraftClient mc = MinecraftClient.getInstance();
                    close();
                    Freecam.toggle(mc);
                });
                cam.value = () -> Freecam.active ? "Выключить" : "Включить";
                r.add(cam);
                r.add(toggle("Полная яркость", "Видно в темноте, как с ночным зрением", () -> Config.fullbright, () -> Config.fullbright = !Config.fullbright));
            }
            default -> {
                r.add(toggle("Зум", "Удерживай клавишу C", () -> Config.zoom, () -> Config.zoom = !Config.zoom));
                r.add(swatch("Цвет акцента", "Меняет цвет всех эффектов"));
                r.add(button("Сбросить настройки", "Вернуть всё как было", "Сбросить", Config::reset));
            }
        }
        return r;
    }

    private float scale() {
        return Math.min(1f, Math.min((height - 16f) / PH, (width - 16f) / PW));
    }

    private double lx(double mx) { return (mx - width / 2.0) / scale() + PW / 2.0; }
    private double ly(double my) { return (my - height / 2.0) / scale() + PH / 2.0; }

    private static boolean in(double x, double y, int rx, int ry, int rw, int rh) {
        return x >= rx && x < rx + rw && y >= ry && y < ry + rh;
    }

    private static int sliderX0() { return RX + RW - 112; }
    private static int swatchX0() { return RX + RW - 8 - 128; }

    @Override
    public void render(DrawContext ctx, int mouseX, int mouseY, float delta) {
        TextRenderer tr = textRenderer;
        long now = System.nanoTime();
        float t = Math.min(1f, (now - opened) / 280_000_000f);
        float e = 1f - (1f - t) * (1f - t) * (1f - t);
        float tf = Math.min(1f, (now - tabAt) / 260_000_000f);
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

        // фон, рамка, боковая панель
        Gfx.rect(ctx, -1, -1, PW + 2, PH + 2, 9, Gfx.alpha(accent, 0.55f * e));
        Gfx.rect(ctx, 0, 0, PW, PH, 8, Gfx.alpha(0x0E0818, 0.96f * e));
        int sbCol = Gfx.alpha(0x140C22, 0.96f * e);
        Gfx.rect(ctx, 0, 0, SB, PH, 8, sbCol);
        ctx.fill(SB - 8, 0, SB, PH, sbCol);

        // логотип
        m.push();
        m.translate(14f, 12f, 0f);
        m.scale(1.5f, 1.5f, 1f);
        ctx.drawText(tr, Text.literal("PREFIX").formatted(Formatting.BOLD, Formatting.ITALIC), 0, 0, Gfx.alpha(Gfx.mix(accent, 0xFFFFFF, 0.3f), e), true);
        m.pop();
        ctx.drawText(tr, "Visuals 1.0.0", 14, 30, Gfx.alpha(0x9A8FB5, e), false);

        // вкладки
        for (int i = 0; i < TABS.length; i++) {
            int x = 10, y = 50 + i * 28, w = SB - 20, h = 23;
            boolean sel = i == tab, hov = in(mx, my, x, y, w, h);
            float hv = Anim.to("tab" + i, sel ? 1f : hov ? 0.5f : 0f, 14f);
            if (hv > 0.02f) Gfx.rect(ctx, x, y, w, h, 6, Gfx.alpha(accent, (0.15f + 0.3f * hv) * e));
            if (sel) ctx.fill(x, y + 4, x + 2, y + h - 4, Gfx.alpha(accent, e));
            Gfx.rect(ctx, x + 6, y + 5, 13, 13, 4, Gfx.alpha(sel ? accent : 0x3A3050, e));
            String letter = TABS[i].substring(0, 1);
            ctx.drawText(tr, letter, x + 6 + (13 - tr.getWidth(letter)) / 2, y + 7, Gfx.alpha(0xFFFFFF, e), false);
            ctx.drawText(tr, TABS[i], x + 26, y + 8, Gfx.alpha(sel ? 0xFFFFFF : 0xB9B0D0, e), false);
        }
        ctx.drawText(tr, "Играй. Побеждай.", 14, PH - 16, Gfx.alpha(0x6F6585, e), false);

        // заголовок вкладки
        float ease = 1f - (1f - tf) * (1f - tf);
        float ox = (1f - ease) * 12f;
        m.push();
        m.translate(RX + ox, 11f, 0f);
        m.scale(1.3f, 1.3f, 1f);
        ctx.drawText(tr, TABS[tab], 0, 0, Gfx.alpha(0xFFFFFF, e * ease), true);
        m.pop();
        ctx.drawText(tr, SUBS[tab], (int) (RX + ox), 30, Gfx.alpha(0x9A8FB5, e * ease), false);

        // кнопка закрытия
        boolean ch = in(mx, my, PW - 30, 10, 18, 18);
        float cv = Anim.to("close", ch ? 1f : 0f, 14f);
        Gfx.rect(ctx, PW - 30, 10, 18, 18, 5, Gfx.alpha(Gfx.mix(0x241838, accent, cv * 0.6f), e));
        ctx.drawText(tr, "×", PW - 30 + (18 - tr.getWidth("×")) / 2, 15, Gfx.alpha(0xFFFFFF, e), false);

        // строки
        List<Row> rows = rows();
        for (int i = 0; i < rows.size(); i++) {
            Row r = rows.get(i);
            float rt = Math.max(0f, Math.min(1f, ease * 1.6f - i * 0.08f));
            float ra = e * rt;
            int x = RX + (int) ((1f - rt) * 14f), y = RY + i * RH;
            int rh = RH - 3;

            boolean hov = in(mx, my, RX, y, RW, rh);
            float hv = Anim.to("row" + tab + "_" + i, hov ? 1f : 0f, 14f);
            Gfx.rect(ctx, x, y, RW, rh, 5, Gfx.alpha(Gfx.mix(0x1A1326, 0x2E2245, hv), ra));
            Gfx.rect(ctx, x + 5, y + 5, 13, 13, 4, Gfx.alpha(accent, 0.85f * ra));
            String letter = r.title.substring(0, 1);
            ctx.drawText(tr, letter, x + 5 + (13 - tr.getWidth(letter)) / 2, y + 7, Gfx.alpha(0xFFFFFF, ra), false);
            ctx.drawText(tr, r.title, x + 24, y + 4, Gfx.alpha(0xF1ECFF, ra), false);
            ctx.drawText(tr, r.sub, x + 24, y + 14, Gfx.alpha(0x8A7FA6, ra), false);

            switch (r.kind) {
                case TOGGLE -> {
                    float on = Anim.to("t" + tab + "_" + i, r.on.getAsBoolean() ? 1f : 0f, 14f);
                    int px = x + RW - 36, py = y + 5;
                    Gfx.rect(ctx, px, py, 26, 12, 6, Gfx.alpha(Gfx.mix(0x3A3050, accent, on), ra));
                    Gfx.rect(ctx, px + 2 + (int) (on * 14), py + 2, 8, 8, 4, Gfx.alpha(0xFFFFFF, ra));
                }
                case CYCLE, BUTTON -> {
                    String v = r.value.get();
                    Gfx.rect(ctx, x + RW - 12 - tr.getWidth(v), y + 4, tr.getWidth(v) + 8, 14, 5, Gfx.alpha(accent, 0.3f * ra));
                    ctx.drawText(tr, v, x + RW - 8 - tr.getWidth(v), y + 7, Gfx.alpha(Gfx.mix(accent, 0xFFFFFF, 0.5f), ra), false);
                }
                case SLIDER -> {
                    int x0 = sliderX0() + (x - RX);
                    double val = Math.max(0, Math.min(1, r.slider.getAsDouble()));
                    Gfx.rect(ctx, x0, y + 9, 100, 5, 2, Gfx.alpha(0x2A2040, ra));
                    Gfx.rect(ctx, x0, y + 9, Math.max(4, (int) (100 * val)), 5, 2, Gfx.alpha(accent, ra));
                    Gfx.rect(ctx, x0 + (int) (100 * val) - 3, y + 6, 7, 11, 3, Gfx.alpha(0xFFFFFF, ra));
                }
                case SWATCH -> {
                    for (int c = 0; c < COLORS.length; c++) {
                        int sx = swatchX0() + (x - RX) + c * 16, sy = y + 5;
                        boolean sel = (COLORS[c] & 0xFFFFFF) == (accent & 0xFFFFFF);
                        if (sel) Gfx.rect(ctx, sx - 1, sy - 1, 14, 14, 4, Gfx.alpha(0xFFFFFF, ra));
                        Gfx.rect(ctx, sx, sy, 12, 12, 3, Gfx.alpha(COLORS[c], ra));
                    }
                }
                default -> { }
            }
        }
        m.pop();
    }

    private void setSliderFrom(Row r, double mx) {
        r.setSlider.accept((mx - sliderX0()) / 100.0);
    }

    @Override
    public boolean mouseClicked(double mouseX, double mouseY, int button) {
        double mx = lx(mouseX), my = ly(mouseY);

        if (in(mx, my, PW - 30, 10, 18, 18)) { close(); return true; }

        for (int i = 0; i < TABS.length; i++) {
            if (in(mx, my, 10, 50 + i * 28, SB - 20, 23)) {
                if (tab != i) { tab = i; tabAt = System.nanoTime(); }
                return true;
            }
        }

        List<Row> rows = rows();
        for (int i = 0; i < rows.size(); i++) {
            Row r = rows.get(i);
            int y = RY + i * RH;
            if (!in(mx, my, RX, y, RW, RH - 3)) continue;
            switch (r.kind) {
                case SLIDER -> { dragRow = r; setSliderFrom(r, mx); }
                case SWATCH -> {
                    int idx = (int) Math.floor((mx - swatchX0()) / 16.0);
                    if (idx >= 0 && idx < COLORS.length) { Config.accent = COLORS[idx]; Config.save(); }
                }
                default -> r.action.run();
            }
            return true;
        }
        return super.mouseClicked(mouseX, mouseY, button);
    }

    @Override
    public boolean mouseDragged(double mouseX, double mouseY, int button, double deltaX, double deltaY) {
        if (dragRow != null) {
            setSliderFrom(dragRow, lx(mouseX));
            return true;
        }
        return super.mouseDragged(mouseX, mouseY, button, deltaX, deltaY);
    }

    @Override
    public boolean mouseReleased(double mouseX, double mouseY, int button) {
        if (dragRow != null) {
            dragRow = null;
            Config.save();
        }
        return super.mouseReleased(mouseX, mouseY, button);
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
