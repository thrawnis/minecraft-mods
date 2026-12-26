package mods.hitflash;

/** Added to what the game prepares for drawing an entity. */
public interface FlashingState {
	boolean hitflash$isFlashing();

	void hitflash$setFlashing(boolean flashing);
}
