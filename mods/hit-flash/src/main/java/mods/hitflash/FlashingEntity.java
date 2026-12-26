package mods.hitflash;

/** Added to every living entity: remembers your last hit on it. */
public interface FlashingEntity {
	/** You swung at it (it may not take damage). */
	void hitflash$swungAt();

	/** True if your hit is the latest damage it took. */
	boolean hitflash$hitByYou();

	/** True while it should be dark red. The time starts when the flash is first drawn. */
	boolean hitflash$flashing(float partialTicks);
}
