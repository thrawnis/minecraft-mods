package mods.goldenhunger;

import net.fabricmc.api.ClientModInitializer;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElement;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElementRegistry;
import net.fabricmc.fabric.api.client.rendering.v1.hud.VanillaHudElements;
import net.minecraft.client.DeltaTracker;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.GuiGraphicsExtractor;
import net.minecraft.client.server.IntegratedServer;
import net.minecraft.resources.Identifier;
import net.minecraft.server.level.ServerPlayer;

/** A golden outline on the hunger bar for saturation: the extra food that's used up before your hunger goes down. */
public class GoldenHunger implements ClientModInitializer {
	/** Four pictures side by side: a quarter, half, three quarters and a whole piece. */
	private static final Identifier OUTLINE = Identifier.fromNamespaceAndPath("goldenhunger", "textures/outline.png");

	/** Golden quarters (0 to 40) in the last frame, and how many frames were drawn (for the in-game tests). */
	public static int shown;
	public static int frames;

	@Override
	public void onInitializeClient() {
		// Drawn together with the hunger bar, so it's hidden whenever that is (creative mode, riding a horse, F1).
		HudElementRegistry.attachElementAfter(VanillaHudElements.FOOD_BAR, Identifier.fromNamespaceAndPath("goldenhunger", "outline"), new Outline());
	}

	/** The game stopped passing the time between frames in 26.4, so this answers to both forms of the call. */
	static final class Outline implements HudElement {
		@Override
		public void extractRenderState(GuiGraphicsExtractor g, DeltaTracker delta) { // up to 26.3
			draw(g);
		}

		public void extractRenderState(GuiGraphicsExtractor g) { // 26.4 and newer
			draw(g);
		}
	}

	private static void draw(GuiGraphicsExtractor g) {
		Minecraft mc = Minecraft.getInstance();
		if (mc.player == null) return;
		frames++;
		shown = quarters(saturation(mc));
		int right = g.guiWidth() / 2 + 91, y = g.guiHeight() - 39; // where the game puts the hunger bar
		for (int i = 0; i * 4 < shown; i++) {
			int part = Math.min(4, shown - i * 4) - 1;
			int x = right - i * 8 - 9;
			g.blit(OUTLINE, x, y, x + 9, y + 9, part / 4F, (part + 1) / 4F, 0, 1);
		}
	}

	/** Each of the 10 pieces is worth 2 saturation. Rounded up, so the last bit shows until it's really gone. */
	public static int quarters(float saturation) {
		return Math.clamp((int) Math.ceil(saturation * 2), 0, 40);
	}

	/**
	 * In your own world the exact value is at hand. A server only tells it along with your health and hunger, so there it can
	 * be a little behind.
	 */
	private static float saturation(Minecraft mc) {
		IntegratedServer own = mc.getSingleplayerServer();
		ServerPlayer me = own == null ? null : own.getPlayerList().getPlayer(mc.player.getUUID());
		return (me == null ? mc.player : me).getFoodData().getSaturationLevel();
	}
}
