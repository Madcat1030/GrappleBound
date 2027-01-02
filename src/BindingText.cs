namespace GrappleBound
{
    internal static class BindingText
    {
        internal const string Warning = "Don't lose them.";

        // Trinket.GetDescription supplies the heading and a gray line for flavor text.
        internal const string Picker =
            "You can barely walk or climb, and jumping is out of the question. " +
            "But hey, at least you've got a pair of highly experimental pitons from the Delta labs.";

        internal const string ForSale =
            "<color=#36F3FF>Minor Artifact: " + Rules.ItemName + "</color>\n" +
            "This highly experimental Piton from the Delta Labs can be reused. " +
            "A small label reads \"Work In Progress, do not lose.\"";

        // UI_Perk_Icon supplies the heading and excludes flavorText. Perk.GetDescription
        // inserts the native sign colors and one space in place of each (-) or (+).
        private const string Stats =
            "<color=white>(-)20% Reach\n" +
            "(-)75% Climb Speed\n" +
            "(-)90% Walk Speed\n" +
            "(-)100% Jump Height\n" +
            "(+)2 Bound Grapple Pitons\n" +
            "Bound Grapple Pitons can be retrieved by jumping or firing another Grapple Piton, " +
            "if they are fully anchored and retracted.</color>\n";

        internal const string Inventory =
            Stats + "<color=#808080><wave a=0.25 f=0.75>" + Warning + "</wave></color>";
    }
}
