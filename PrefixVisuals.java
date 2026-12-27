package com.prefix.visuals;

import net.fabricmc.api.ClientModInitializer;
import net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents;
import net.fabricmc.fabric.api.client.keybinding.v1.KeyBindingHelper;
import net.fabricmc.fabric.api.client.rendering.v1.HudRenderCallback;
import net.minecraft.client.option.KeyBinding;
import net.minecraft.client.util.InputUtil;
import org.lwjgl.glfw.GLFW;

public class PrefixVisuals implements ClientModInitializer {
    public static KeyBinding menuKey;
    public static KeyBinding zoomKey;
    public static KeyBinding freecamKey;

    @Override
    public void onInitializeClient() {
        Config.load();

        menuKey = KeyBindingHelper.registerKeyBinding(new KeyBinding(
                "key.prefixvisuals.menu", InputUtil.Type.KEYSYM, GLFW.GLFW_KEY_RIGHT_SHIFT, "category.prefixvisuals"));
        zoomKey = KeyBindingHelper.registerKeyBinding(new KeyBinding(
                "key.prefixvisuals.zoom", InputUtil.Type.KEYSYM, GLFW.GLFW_KEY_C, "category.prefixvisuals"));

        freecamKey = KeyBindingHelper.registerKeyBinding(new KeyBinding(
                "key.prefixvisuals.freecam", InputUtil.Type.KEYSYM, GLFW.GLFW_KEY_V, "category.prefixvisuals"));

        ClientTickEvents.START_CLIENT_TICK.register(Freecam::preTick);

        ClientTickEvents.END_CLIENT_TICK.register(client -> {
            while (menuKey.wasPressed()) {
                if (client.currentScreen == null) client.setScreen(new MenuScreen());
            }
            while (freecamKey.wasPressed()) {
                if (client.currentScreen == null) Freecam.toggle(client);
            }
            Freecam.tick(client);
            Fullbright.tick(client);
            NameTags.tick(client);
            Ambient.tick(client);
            Presence.tick(client);
        });

        HudRenderCallback.EVENT.register(VisualsHud::render);
    }
}
