using System.Collections.Generic;

namespace Doomfist
{
    internal static class English
    {
        internal static readonly Dictionary<string,string> Text = new Dictionary<string,string>
        {
            ["NAME"]="Doomfist",
            ["TITLE"]="Thunder Gauntlet",
            ["BIO"]="Drive groups of enemies into walls. Use Seismic Slam to reposition and charge Rocket Punch in midair. You can look anywhere during the dash. Meteor Strike lets you escape danger, recover health and empower your next punch.",
            ["OUT"]="And so he left, ready for the next conflict.",
            ["LOST"]="And so he vanished, leaving sparks among the rubble.",
            ["PASSIVE"]="The Best Defense",
            ["PASSIVE_DESC"]="Rocket Punch, Seismic Slam and Meteor Strike grant a barrier for <style=cIsHealing>5% of maximum health</style> per enemy hit, up to 40% per cast.",
            ["Primary"]="Hand Cannon",
            ["Primary_DESC"]="Fire 11 pellets for <style=cIsDamage>60% damage each</style>. Holds four rounds. Reloading begins 0.5 seconds after firing and restores one round every 0.5 seconds. Firing resets progress.",
            ["Secondary"]="Rocket Punch",
            ["Secondary_DESC"]="Hold to charge. Jump during the dash to cancel or use Seismic Slam to super jump. Release to dash horizontally, knocking back and stunning enemies. Deal <style=cIsDamage>600–1600% damage</style> after 0.15 s. A wall impact deals another 200–600% and immediately applies any pending punch damage. Empowerment increases damage by 50%.",
            ["Utility"]="Seismic Slam",
            ["Utility_DESC"]="Leap upward. Brake or steer sideways in midair. On landing, send a shockwave 28.6 m forward, launching and rooting enemies. Each target takes <style=cIsDamage>600–1800% damage</style> 0.1 seconds later. Damage peaks after 2 seconds in the air.",
            ["Special"]="Meteor Strike",
            ["Special_DESC"]="Cleanse yourself and ascend. Move and look around for up to 4 seconds. Hold secondary to target ledges up to 50 m higher per press. Confirm with primary or special. After a 0.5 second warning, descend in 0.2 seconds. Deal <style=cIsDamage>4000% damage</style> within 8 m or 1600% out to 25 m. Slow enemies for 3 seconds and empower your next punch.",
            ["FULL"]="FULL"
        };
    }
}
