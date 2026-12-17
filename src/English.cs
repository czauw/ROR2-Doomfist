using System.Collections.Generic;

namespace Doomfist
{
    internal static class English
    {
        internal static readonly Dictionary<string,string> Text = new Dictionary<string,string>
        {
            ["NAME"]="Doomfist",
            ["TITLE"]="Thunder Gauntlet",
            ["BIO"]="Doomfist is a highly mobile brawler who dives into crowds and sends entire groups of enemies crashing into walls.<style=cSub>\n\n< ! > The more enemies you hit, the more barrier you gain from The Best Defense. Aim for the middle of the pack!\n\n< ! > Knocking enemies out of reach with Rocket Punch? Circle around until their backs are against a wall.\n\n< ! > Use Seismic Slam mid-dash to carry the momentum of Rocket Punch across wide gaps.\n\n< ! > When surrounded, use Meteor Strike to escape. Let your enemies bunch up, then come crashing down!</style>",
            ["OUT"]="And so he left, ready for the next conflict.",
            ["LOST"]="And so he vanished, leaving sparks among the rubble.",
            ["PASSIVE"]="The Best Defense",
            ["PASSIVE_DESC"]="Skills other than Hand Cannon grant a temporary barrier for <style=cIsHealing>5% of your maximum health</style> per enemy hit.",
            ["Primary"]="Hand Cannon",
            ["Primary_DESC"]="Fire a burst of pellets from your knuckles for <style=cIsDamage>11 × 60% damage</style>. Reloads automatically when you stop firing.",
            ["Secondary"]="Rocket Punch",
            ["Secondary_DESC"]="Hold to charge. Release to dash forward and knock enemies back for <style=cIsDamage>600%–1600% damage</style>. Enemies that hit a wall take an additional <style=cIsDamage>200%–600% damage</style>.",
            ["Utility"]="Seismic Slam",
            ["Utility_DESC"]="Leap up and slam the ground, sending a shockwave forward that launches enemies for <style=cIsDamage>600%–1800% damage</style>. Damage increases with time spent airborne.",
            ["Special"]="Meteor Strike",
            ["Special_DESC"]="Soar into the sky and crash down at a target location for <style=cIsDamage>1600% damage</style>, increased to <style=cIsDamage>4000%</style> at the center. Empower your next <style=cIsUtility>Rocket Punch</style>.",
            ["FULL"]="FULL"
        };
    }
}
