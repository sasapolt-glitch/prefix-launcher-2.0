package com.prefix.visuals.mixin;

import com.prefix.visuals.NameTags;
import net.minecraft.client.render.entity.LivingEntityRenderer;
import net.minecraft.entity.LivingEntity;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfoReturnable;

/** Minecraft 1.21.2 и новее: hasLabel(LivingEntity, double). Для старых версий этот миксин просто пропускается. */
@Mixin(LivingEntityRenderer.class)
public abstract class NameTagMixin {
    @Inject(method = "hasLabel(Lnet/minecraft/entity/LivingEntity;D)Z", at = @At("HEAD"), require = 0)
    private void prefixvisuals$begin(LivingEntity entity, double squaredDistance, CallbackInfoReturnable<Boolean> cir) {
        NameTags.begin(entity);
    }

    @Inject(method = "hasLabel(Lnet/minecraft/entity/LivingEntity;D)Z", at = @At("RETURN"), require = 0)
    private void prefixvisuals$end(LivingEntity entity, double squaredDistance, CallbackInfoReturnable<Boolean> cir) {
        NameTags.end();
    }
}
