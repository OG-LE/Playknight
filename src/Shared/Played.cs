// What to say about a game with no hours and no last-played date. Compiled into both Aura Home and Aura Tidy.
using System;
using Playnite.SDK.Models;

namespace Aura
{
    public static class PlayRecord
    {
        static readonly Guid Steam = new Guid("cb91dfc9-b977-43bf-8e70-55f46e410fab"), Xbox = new Guid("7e4fbb5e-2ae3-48d4-8ba0-6b30e7a4e287");
        // Only Steam and Xbox report play time here. For the other stores an empty record proves nothing.
        public static bool Known(Game g) { return g.PluginId == Steam || g.PluginId == Xbox; }
        public static string None(Game g) { return Known(g) ? "Not played yet" : "No play record"; }
    }
}
