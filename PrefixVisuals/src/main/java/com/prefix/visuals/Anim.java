package com.prefix.visuals;

import java.util.HashMap;
import java.util.Map;

/** Плавные анимации: значение само "подтягивается" к цели. Вызывать раз за кадр на ключ. */
public final class Anim {
    private static final Map<String, Float> VALUES = new HashMap<>();
    private static final Map<String, Long> TIMES = new HashMap<>();

    private Anim() {}

    public static float to(String key, float target, float speed) {
        long now = System.nanoTime();
        Float v = VALUES.get(key);
        Long t = TIMES.get(key);
        float val = v == null ? target : v;
        float dt = t == null ? 0f : Math.min(0.1f, (now - t) / 1_000_000_000f);
        val += (target - val) * Math.min(1f, dt * speed);
        VALUES.put(key, val);
        TIMES.put(key, now);
        return val;
    }
}
