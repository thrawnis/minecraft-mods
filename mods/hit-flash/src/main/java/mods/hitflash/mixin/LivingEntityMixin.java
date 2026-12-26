package mods.hitflash.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.Unique;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

import mods.hitflash.FlashingEntity;
import mods.hitflash.HitFlash;
import net.minecraft.client.Minecraft;
import net.minecraft.tags.DamageTypeTags;
import net.minecraft.world.damagesource.DamageSource;
import net.minecraft.world.entity.LivingEntity;

@Mixin(LivingEntity.class)
public abstract class LivingEntityMixin implements FlashingEntity {
	@Unique
	private static final int SWING_WINDOW = 10; // ticks

	@Unique
	private boolean hitflash$yours;
	@Unique
	private float hitflash$start = Float.NaN;
	@Unique
	private int hitflash$swing = Integer.MIN_VALUE / 2;

	// The server tells everyone nearby who hurt whom. This only runs in the client.
	@Inject(method = "handleDamageEvent", at = @At("HEAD"))
	private void hitflash$onDamage(DamageSource source, CallbackInfo ci) {
		LivingEntity self = (LivingEntity) (Object) this;
		LivingEntity you = Minecraft.getInstance().player;
		// Some servers don't say who did it: then it's yours if you just swung at it.
		boolean unknown = source.getEntity() == null && !source.is(DamageTypeTags.IS_FIRE) && self.tickCount - this.hitflash$swing <= SWING_WINDOW;
		this.hitflash$yours = you != null && self != you && (source.getEntity() == you || unknown);
		this.hitflash$start = Float.NaN;
	}

	@Override
	public void hitflash$swungAt() {
		this.hitflash$swing = ((LivingEntity) (Object) this).tickCount;
	}

	@Override
	public boolean hitflash$hitByYou() {
		return this.hitflash$yours;
	}

	@Override
	public boolean hitflash$flashing(float partialTicks) {
		if (!this.hitflash$yours) {
			return false;
		}
		LivingEntity self = (LivingEntity) (Object) this;
		if (self.deathTime > 0) {
			return true; // the game keeps dying mobs red as they fall over
		}
		float now = self.tickCount + partialTicks;
		if (Float.isNaN(this.hitflash$start)) {
			if (self.hurtTime <= 0) {
				return false; // you weren't looking when it was hit
			}
			this.hitflash$start = now;
		}
		return now - this.hitflash$start < HitFlash.ticks() - 0.001F;
	}
}
