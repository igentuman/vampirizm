namespace Vampirizm.Combat
{
    internal static class HitSource
    {
        private static int _depth;
        private static bool _silver;

        internal static bool IsSilver => _depth > 0 && _silver;

        internal static bool Enter(ItemDrop.ItemData weapon, ItemDrop.ItemData ammo)
        {
            bool previous = _silver;
            _depth++;
            _silver = SilverRegistry.IsSilver(weapon) || SilverRegistry.IsSilver(ammo);
            return previous;
        }

        internal static void Exit(bool previous)
        {
            if (_depth > 0) _depth--;
            _silver = _depth > 0 && previous;
        }
    }
}
