package com.prefix.visuals.mixin;

import com.prefix.visuals.Config;
import com.prefix.visuals.Freecam;
import net.minecraft.client.MinecraftClient;
import net.minecraft.client.render.entity.LivingEntityRenderer;
import net.minecraft.entity.Entity;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Redirect;

/**
 * Ники над игроками.
 *  1) Свой ник виден от 3-го лица (F5) и в свободной камере.
 *  2) Ники остаются видны, когда скрыт интерфейс (F1).
 * Мы подменяем два вызова внутри hasLabel, поэтому код не зависит от версии Minecraft.
 */
@Mixin(LivingEntityRenderer.class)
public abstract class LivingEntityRendererMixin {
    @Redirect(method = "hasLabel",
            at = @At(value = "INVOKE", target = "Lnet/minecraft/client/MinecraftClient;getCameraEntity()Lnet/minecraft/entity/Entity;"),
            require = 0)
    private Entity prefixvisuals$camera(MinecraftClient mc) {
        Entity cam = mc.getCameraEntity();
        if (Config.enabled && Config.ownNick && cam != null && cam == mc.player
                && (Freecam.active || !mc.options.getPerspective().isFirstPerson())) {
            return null; // игрок больше не считается «камерой», и его ник рисуется как у остальных
        }
        return cam;
    }

    @Redirect(method = "hasLabel",
            at = @At(value = "INVOKE", target = "Lnet/minecraft/client/MinecraftClient;isHudEnabled()Z"),
            require = 0)
    private boolean prefixvisuals$hud() {
        return MinecraftClient.isHudEnabled() || (Config.enabled && Config.nicksHud);
    }
}
