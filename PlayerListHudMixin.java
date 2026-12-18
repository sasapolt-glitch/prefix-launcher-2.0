package com.prefix.visuals.mixin;

import com.prefix.visuals.Config;
import com.prefix.visuals.Friends;
import net.minecraft.client.gui.hud.PlayerListHud;
import net.minecraft.client.network.PlayerListEntry;
import net.minecraft.text.Text;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfoReturnable;

/** Ник друга во вкладке игроков (Tab). */
@Mixin(PlayerListHud.class)
public abstract class PlayerListHudMixin {
    @Inject(method = "getPlayerName", at = @At("RETURN"), cancellable = true, require = 0)
    private void prefixvisuals$friend(PlayerListEntry entry, CallbackInfoReturnable<Text> cir) {
        if (!Config.enabled) return;
        Text name = cir.getReturnValue();
        if (name == null || Friends.isDecorated(name)) return;
        if (!Friends.containsFriend(name.getString())) return;
        cir.setReturnValue(Friends.decorate(name));
    }
}
