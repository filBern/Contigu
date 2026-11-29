namespace Contigu.Core
{
    /// <summary>
    /// Garden tools: one-use tools carried on the belt (<see cref="GardenToolCatalog.Slots"/> at a time), bought in the Workshop's Tool Pack or found in a boost,
    /// and used during a round, any time before a seed is placed. Ids are saved: only append.
    /// </summary>
    public enum GardenTool
    {
        Shears,
        Trowel,
        WateringCan,
        Scarecrow
    }

    public static class GardenToolCatalog
    {
        public const int Slots = 2;

        public static readonly GardenTool[] All = { GardenTool.Shears, GardenTool.Trowel, GardenTool.WateringCan, GardenTool.Scarecrow };

        public static string Name(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.Shears: return "Shears";
                case GardenTool.Trowel: return "Trowel";
                case GardenTool.WateringCan: return "Watering Can";
                default: return "Scarecrow";
            }
        }

        public static string Description(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.Shears: return "Cut one planted tile out of the garden (no score). Locked tiles and Bastion tiles cannot be cut.";
                case GardenTool.Trowel: return "Move one planted tile to an empty plot. It keeps everything it carries.";
                case GardenTool.WateringCan: return "Swap one seed of your hand for a new one from the bag.";
                default: return "The pests skip their next Shuffle trick.";
            }
        }
    }
}
