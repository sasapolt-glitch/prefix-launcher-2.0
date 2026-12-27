package com.prefix.visuals.mixin;

import com.prefix.visuals.Freecam;
import net.minecraft.client.render.Camera;
import net.minecraft.entity.Entity;
import net.minecraft.util.math.MathHelper;
import net.minecraft.world.BlockView;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.Shadow;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

/** Свободная камера: после обычного расчёта переносим камеру в свою точку. Игрок при этом остаётся на месте. */
@Mixin(Camera.class)
public abstract class CameraMixin {
    @Shadow
    private boolean thirdPerson;

    @Shadow
    protected abstract void setPos(double x, double y, double z);

    @Inject(method = "update", at = @At("RETURN"), require = 0)
    private void prefixvisuals$freecam(BlockView area, Entity focusedEntity, boolean thirdPerson, boolean inverseView,
                                       float tickDelta, CallbackInfo ci) {
        if (!Freecam.active) return;
        Freecam.cameraHooked = true;
        this.setPos(
                MathHelper.lerp(tickDelta, Freecam.prevX, Freecam.x),
                MathHelper.lerp(tickDelta, Freecam.prevY, Freecam.y),
                MathHelper.lerp(tickDelta, Freecam.prevZ, Freecam.z));
        this.thirdPerson = true; // чтобы модель игрока было видно
    }
}
