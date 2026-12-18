package com.prefix.visuals.mixin;

import com.prefix.visuals.Config;
import com.prefix.visuals.Friends;
import net.minecraft.client.MinecraftClient;
import net.minecraft.client.network.AbstractClientPlayerEntity;
import net.minecraft.entity.player.PlayerEntity;
import net.minecraft.text.Text;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfoReturnable;

/** Запасной вариант: в некоторых версиях PlayerEntity сам переопределяет getDisplayName. Если такого метода нет, миксин молча пропускается. */
@Mixin(PlayerEntity.class)
public abstract class PlayerEntityMixin {
    @Inject(method = "getDisplayName", at = @At("RETURN"), cancellable = true, require = 0)
    private void prefixvisuals$friend(CallbackInfoReturnable<Text> cir) {
        if (!Config.enabled) return;
        if (!((Object) this instanceof AbstractClientPlayerEntity player)) return;
        if (player == MinecraftClient.getInstance().player) return;
        if (!Friends.isFriend(player.getName().getString())) return;
        cir.setReturnValue(Friends.decorate(cir.getReturnValue()));
    }
}
