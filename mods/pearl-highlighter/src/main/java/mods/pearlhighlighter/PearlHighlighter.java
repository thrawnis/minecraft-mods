package mods.pearlhighlighter;

import com.mojang.blaze3d.vertex.PoseStack;

import net.fabricmc.api.ClientModInitializer;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.Font;
import net.minecraft.client.renderer.SubmitNodeCollector;
import net.minecraft.network.chat.Component;
import net.minecraft.network.chat.FontDescription;
import net.minecraft.network.chat.Style;
import net.minecraft.resources.Identifier;
import net.minecraft.util.FormattedCharSequence;
import net.minecraft.world.entity.Entity;
import net.minecraft.world.entity.projectile.throwableitemprojectile.ThrownEnderpearl;

/** Ender Pearls thrown by opponents are bright red, with a red glow around them. */
public class PearlHighlighter implements ClientModInitializer {
	/** Remembers, from when a thrown item is looked at until it's drawn, that it's an opponent's pearl. */
	public interface Marked {
		boolean pearlhighlighter$isRed();

		void pearlhighlighter$setRed(boolean red);
	}

	private static final int FULL_BRIGHT = 0xF000F0, WHITE = 0xFFFFFFFF;
	/** How large the picture is, glow included, in blocks. It's 16 units wide. */
	private static final float SIZE = 1.0F;
	/** From this many blocks away it's drawn larger, so it doesn't shrink to a dot; at most this many times. */
	private static final float FAR = 16, MOST = 4;

	/**
	 * The picture is a letter in a font of its own. Text keeps its exact colours, whatever the light is, and walls hide it
	 * like anything else.
	 */
	private static final FormattedCharSequence PICTURE = Component.literal("o").withStyle(Style.EMPTY
			.withFont(new FontDescription.Resource(Identifier.fromNamespaceAndPath("pearlhighlighter", "pearl")))).getVisualOrderText();

	@Override
	public void onInitializeClient() {
	}

	/** An Ender Pearl thrown by someone else, who isn't on your team. */
	public static boolean isOpponentPearl(Entity entity) {
		Minecraft mc = Minecraft.getInstance();
		if (!(entity instanceof ThrownEnderpearl pearl) || mc.player == null) return false;
		Entity thrower = pearl.getOwner();
		// The game doesn't know throwers who are too far away to see: those aren't you either.
		return thrower == null || !thrower.getUUID().equals(mc.player.getUUID()) && !mc.player.isAlliedTo(thrower);
	}

	/** Draws the red pearl instead of the normal one. `pose` is at the pearl, turned towards you. */
	public static void draw(PoseStack pose, SubmitNodeCollector collector, double distanceSquared) {
		float scale = SIZE / 16 * Math.clamp((float) Math.sqrt(distanceSquared) / FAR, 1, MOST);
		pose.pushPose();
		pose.translate(0, 0.125F, 0); // the middle of the pearl
		pose.scale(scale, -scale, scale);
		collector.submitText(pose, -8, -8, PICTURE, false, Font.DisplayMode.NORMAL, FULL_BRIGHT, WHITE, 0, 0);
		pose.popPose();
	}
}
