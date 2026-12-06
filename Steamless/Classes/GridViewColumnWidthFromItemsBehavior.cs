/**
 * Steamless - Copyright (c) 2015 - 2024 atom0s [atom0s@live.com]
 *
 * This work is licensed under the Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International License.
 * To view a copy of this license, visit http://creativecommons.org/licenses/by-nc-nd/4.0/ or send a letter to
 * Creative Commons, PO Box 1866, Mountain View, CA 94042, USA.
 *
 * By using Steamless, you agree to the above license and its terms.
 *
 *      Attribution - You must give appropriate credit, provide a link to the license and indicate if changes were
 *                    made. You must do so in any reasonable manner, but not in any way that suggests the licensor
 *                    endorses you or your use.
 *
 *   Non-Commercial - You may not use the material (Steamless) for commercial purposes.
 *
 *   No-Derivatives - If you remix, transform, or build upon the material (Steamless), you may not distribute the
 *                    modified material. You are, however, allowed to submit the modified works back to the original
 *                    Steamless project in attempt to have it added to the original project.
 *
 * You may not apply legal terms or technological measures that legally restrict others
 * from doing anything the license permits.
 *
 * No warranties are given.
 */

namespace Steamless.Classes
{
    using API.Events;
    using System;
    using System.Collections.Specialized;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Media;

    /// <summary>
    /// Attached behavior that automatically resizes the message column width of a <see cref="ListView"/>
    /// based on its log items and scrolls to the latest entry.
    /// </summary>
    public static class GridViewColumnWidthFromItemsBehavior
    {
        private const double DefaultColumnWidth = 600.0;
        private const double ColumnPadding = 24.0;
        private static readonly Typeface s_LogTypeface = new Typeface("Tahoma");
        private static readonly ConditionalWeakTable<ListView, SubscriptionState> s_Subscriptions = new ConditionalWeakTable<ListView, SubscriptionState>();

        private sealed class SubscriptionState
        {
            public INotifyCollectionChanged Collection;
            public NotifyCollectionChangedEventHandler Handler;
            public double MaxTextWidth;
        }

        public static readonly DependencyProperty GridViewColumnWidthFromItemsProperty =
            DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(GridViewColumnWidthFromItemsBehavior), new UIPropertyMetadata(false, OnGridViewColumnWidthFromItemsPropertyChanged));

        /// <summary>
        /// Gets whether automatic column width adjustment is enabled on the target <see cref="DependencyObject"/>.
        /// </summary>
        public static bool GetEnabled(DependencyObject obj)
        {
            return (bool)obj.GetValue(GridViewColumnWidthFromItemsProperty);
        }

        /// <summary>
        /// Sets whether automatic column width adjustment is enabled on the target <see cref="DependencyObject"/>.
        /// </summary>
        public static void SetEnabled(DependencyObject obj, bool value)
        {
            obj.SetValue(GridViewColumnWidthFromItemsProperty, value);
        }

        private static void OnGridViewColumnWidthFromItemsPropertyChanged(DependencyObject dpo, DependencyPropertyChangedEventArgs e)
        {
            if (dpo is ListView lv)
            {
                lv.Loaded -= OnListViewLoaded;
                lv.Unloaded -= OnListViewUnloaded;

                if ((bool)e.NewValue)
                {
                    lv.Loaded += OnListViewLoaded;
                    lv.Unloaded += OnListViewUnloaded;
                }
                else
                {
                    DetachCollectionHandler(lv);
                }
            }
        }

        private static void OnListViewUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is ListView lv)
                DetachCollectionHandler(lv);
        }

        private static void DetachCollectionHandler(ListView lv)
        {
            if (s_Subscriptions.TryGetValue(lv, out var state))
            {
                if (state.Collection != null && state.Handler != null)
                    state.Collection.CollectionChanged -= state.Handler;
                s_Subscriptions.Remove(lv);
            }
        }

        private static double MeasureMessageWidth(string message, double pixelsPerDip)
        {
            if (string.IsNullOrEmpty(message))
                return 0.0;

            var ft = new FormattedText(
                message,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                s_LogTypeface,
                11,
                Brushes.Black,
                pixelsPerDip);

            return ft.Width;
        }

        private static void OnListViewLoaded(object sender, RoutedEventArgs routedEventArgs)
        {
            var lv = sender as ListView;
            var nc = (INotifyCollectionChanged)lv?.Items;

            if (lv == null || nc == null)
                return;

            DetachCollectionHandler(lv);

            var state = new SubscriptionState { Collection = nc };
            state.Handler = (o, args) =>
            {
                if (lv.ItemContainerGenerator.Status != GeneratorStatus.ContainersGenerated)
                    return;

                var pixelsPerDip = VisualTreeHelper.GetDpi(lv).PixelsPerDip;

                if (args.Action == NotifyCollectionChangedAction.Add && args.NewItems != null)
                {
                    // Measure only newly added items in O(1) per log entry..
                    foreach (var item in args.NewItems)
                    {
                        if (item is LogMessageEventArgs msg)
                        {
                            var w = MeasureMessageWidth(msg.Message, pixelsPerDip);
                            if (w > state.MaxTextWidth)
                                state.MaxTextWidth = w;
                        }
                    }
                }
                else
                {
                    // Recompute max width on Reset/Remove/Replace..
                    state.MaxTextWidth = 0.0;
                    foreach (var item in lv.Items)
                    {
                        if (item is LogMessageEventArgs msg)
                        {
                            var w = MeasureMessageWidth(msg.Message, pixelsPerDip);
                            if (w > state.MaxTextWidth)
                                state.MaxTextWidth = w;
                        }
                    }
                }

                // Resize the message column and scroll to the last item..
                var gv = lv.View as GridView;
                if (lv.Items.Count > 0)
                {
                    if (gv != null && gv.Columns.Count > 1)
                        gv.Columns[1].Width = state.MaxTextWidth + ColumnPadding;

                    lv.ScrollIntoView(lv.Items[lv.Items.Count - 1]);
                }
                else
                {
                    if (gv != null && gv.Columns.Count > 1)
                        gv.Columns[1].Width = DefaultColumnWidth;
                }
            };

            s_Subscriptions.Add(lv, state);
            nc.CollectionChanged += state.Handler;
        }
    }
}