package mods.effecttimers;

import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;

import net.fabricmc.api.ClientModInitializer;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElement;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElementRegistry;
import net.fabricmc.fabric.api.client.rendering.v1.hud.VanillaHudElements;
import net.minecraft.client.DeltaTracker;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.GuiGraphicsExtractor;
import net.minecraft.network.chat.Component;
import net.minecraft.network.chat.MutableComponent;
import net.minecraft.resources.Identifier;
import net.minecraft.world.effect.MobEffectInstance;

/** Your potion effects on the left side of the screen, each with the time it has left. */
public class EffectTimers implements ClientModInitializer {
	private static final int MARGIN = 4;
	/** Space kept free at the bottom: always for the hotbar, and when possible for chat messages too. */
	private static final int HOTBAR = 45, CHAT = 135;
	private static final int BACKGROUND = 0x60000000, WHITE = 0xFFFFFFFF, GREY = 0xFFC8C8C8, RED = 0xFFFF5555;
	private static final int ENDING_SOON = 10; // seconds

	/** The lines drawn in the last frame, and how many frames were drawn (for the in-game tests). */
	public static List<String> shown = List.of();
	public static int frames;

	@Override
	public void onInitializeClient() {
		HudElementRegistry.attachElementAfter(VanillaHudElements.HOTBAR, Identifier.fromNamespaceAndPath("effecttimers", "timers"), new Timers());
	}

	/** The game stopped passing the time between frames in 26.4, so this answers to both forms of the call. */
	static final class Timers implements HudElement {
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
		frames++;
		shown = List.of();
		if (mc.player == null || mc.level == null || mc.getDebugOverlay().showDebugScreen()) return; // F3 fills the left side with text
		List<MobEffectInstance> effects = new ArrayList<>(mc.player.getActiveEffects());
		effects.removeIf(e -> !e.showIcon()); // the server or a command asked to hide it
		if (effects.isEmpty()) return;
		// what runs out first is on top; effects without an end are last
		effects.sort(Comparator.comparingInt((MobEffectInstance e) -> e.isInfiniteDuration() ? Integer.MAX_VALUE : e.getDuration())
				.thenComparing(MobEffectInstance::getDescriptionId));

		// Drawn smaller than the rest of the screen: about two thirds, in whole pixels so the text stays sharp.
		int gui = Math.max(1, mc.getWindow().getGuiScale());
		float scale = Math.max(1, gui * 2 / 3) / (float) gui;
		int screen = (int) (g.guiHeight() / scale), hotbar = (int) (HOTBAR / scale), chat = (int) (CHAT / scale);
		g.pose().pushMatrix();
		g.pose().scale(scale, scale);

		// With very many effects, switch to small rows without names so they all fit.
		boolean small = effects.size() * 24 > screen - hotbar - MARGIN;
		int row = small ? 12 : 24, icon = small ? 9 : 18;
		int height = effects.size() * row;
		// Halfway down the screen, or a bit higher so they don't cover chat messages.
		int y = Math.max(MARGIN, Math.min((screen - height) / 2, screen - chat - height));

		float tickRate = mc.level.tickRateManager().tickrate();
		List<String> lines = new ArrayList<>();
		for (MobEffectInstance effect : effects) {
			int seconds = effect.isInfiniteDuration() ? -1 : (int) Math.ceil(effect.getDuration() / tickRate);
			String time = time(seconds);
			Component name = name(effect);
			int timeColor = seconds >= 0 && seconds <= ENDING_SOON ? RED : small ? WHITE : GREY;
			int textX = MARGIN + icon + 6;
			int width = small ? mc.font.width(time) : Math.max(mc.font.width(name), mc.font.width(time));
			g.fill(MARGIN, y, textX + width + 4, y + row - 1, BACKGROUND);
			g.blit(texture(effect), MARGIN + 2, y + (row - 1 - icon) / 2, MARGIN + 2 + icon, y + (row - 1 - icon) / 2 + icon, 0, 1, 0, 1);
			if (small) {
				g.text(mc.font, time, textX, y + 2, timeColor);
			} else {
				g.text(mc.font, name, textX, y + 3, WHITE);
				g.text(mc.font, time, textX, y + 13, timeColor);
			}
			lines.add(name.getString() + " " + time);
			y += row;
		}
		g.pose().popMatrix();
		shown = lines;
	}

	/** 8 → "0:08", 90 → "1:30", 3725 → "1:02:05", -1 → "∞" (never ends). */
	public static String time(int seconds) {
		if (seconds < 0) return "∞";
		int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
		return h > 0 ? String.format("%d:%02d:%02d", h, m, s) : String.format("%d:%02d", m, s);
	}

	private static Component name(MobEffectInstance effect) {
		MutableComponent name = Component.translatable(effect.getDescriptionId());
		int level = effect.getAmplifier() + 1;
		if (level > 1) name.append(" ").append(level <= 10 ? Component.translatable("enchantment.level." + level) : Component.literal(String.valueOf(level)));
		return name;
	}

	/** The effect's own icon, so resource packs and effects from other mods work. */
	private static Identifier texture(MobEffectInstance effect) {
		return effect.getEffect().unwrapKey().orElseThrow().identifier().withPath(path -> "textures/mob_effect/" + path + ".png");
	}
}
