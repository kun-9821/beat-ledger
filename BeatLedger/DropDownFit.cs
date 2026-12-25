namespace BeatLedger
{
    /// <summary>
    /// A drop-down list narrower than its items: the list that opens is widened to show every item whole (the box itself keeps its
    /// width), within the screen
    /// </summary>
    static class DropDownFit
    {
        /// <summary>Widens the box's list when it opens; returns the box, for field initializers</summary>
        public static ComboBox Attach(ComboBox box)
        {
            box.DropDown += (_, _) =>
            {
                int widest = 0;
                foreach (var item in box.Items)
                {
                    widest = Math.Max(widest, TextRenderer.MeasureText(box.GetItemText(item), box.Font).Width);
                }
                /* Room for the vertical scroll bar when the list scrolls, and a little margin */
                int extra = box.Items.Count > box.MaxDropDownItems ? SystemInformation.VerticalScrollBarWidth : 0;
                int width = widest + extra + box.LogicalToDeviceUnits(8);
                int screen = Screen.FromControl(box).WorkingArea.Width;
                box.DropDownWidth = Math.Min(Math.Max(box.Width, width), screen);
            };
            return box;
        }
    }
}
