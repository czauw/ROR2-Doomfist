using System.Collections.Generic;

namespace Doomfist
{
    internal static class English
    {
        internal static readonly Dictionary<string,string> Text = new Dictionary<string,string>
        {
            ["NAME"]="Doomfist",
            ["TITLE"]="Disciple of Conflict",
            ["BIO"]="Doomfist is a melee survivor who can send an entire crowd flying with a single punch. With any luck, they won’t get far.<style=cSub>\n\n< ! > Aim Rocket Punch at the first monster in line. You’ll knock back the ones behind it, too. A wall at the end of the line makes for a nasty second hit!\n\n< ! > The Best Defense gives you just as much barrier for hitting a Beetle as it does for hitting a Stone Golem. And Beetles tend to come in bunches.\n\n< ! > Rocket Punch doesn’t have to hit anything. Use Seismic Slam partway through your dash and see how far you can fly!\n\n< ! > Attack speed and movement speed both increase the damage of Rocket Punch and Meteor Strike. Care for a Mocha?</style>",
            ["OUT"]="..and so he left, certain the struggle had made him stronger.",
            ["LOST"]="..and so he vanished, leaving behind a stronger opponent.",
            ["PASSIVE"]="The Best Defense",
            ["PASSIVE_DESC"]="Hitting enemies with Rocket Punch, Seismic Slam or Meteor Strike grants a <style=cIsHealing>temporary barrier</style> for <style=cIsHealing>5% of your maximum health</style> per enemy hit, up to <style=cIsHealing>40%</style> per use.",
            ["Primary"]="Hand Cannon",
            ["Primary_DESC"]="Fire <style=cIsDamage>11</style> pellets from your knuckles for <style=cIsDamage>60% damage</style> each. Reload automatically when you stop firing.",
            ["Secondary"]="Rocket Punch",
            ["Secondary_DESC"]="<style=cIsDamage>Stunning</style>. Hold to charge. Release to dash forward and knock back your target and enemies behind it for <style=cIsDamage>495%–1320% damage</style>. Enemies that hit a wall take an additional <style=cIsDamage>165%–495% damage</style>.",
            ["Utility"]="Seismic Slam",
            ["Utility_DESC"]="Leap into the air and slam down, launching enemies in front of you for <style=cIsDamage>450%–1350% damage</style>. The longer you stay airborne, the harder you hit.",
            ["Special"]="Meteor Strike",
            ["Special_DESC"]="<style=cIsHealing>Invulnerable</style>. Soar into the sky and choose where to land. Crash down for <style=cIsDamage>5000% damage</style> and <style=cIsUtility>slow</style> nearby enemies. Enemies at the center take <style=cIsDamage>10000% damage</style>. <style=cIsUtility>Empower</style> your next Rocket Punch.",
            ["Guard"]="Power Block",
            ["Guard_DESC"]="Raise your gauntlet for up to <style=cIsUtility>3s</style>, gaining <style=cIsHealing>immunity to crowd control</style> and reducing damage by <style=cIsHealing>90%</style> from the front and <style=cIsHealing>75%</style> otherwise. Charge over time and when hit. At full charge, reload Hand Cannon, restore <style=cIsUtility>1</style> use each of Rocket Punch and Seismic Slam and <style=cIsUtility>supercharge</style> the next use of each.",
            ["KEYWORD_PUNCH_SCALING"]="<style=cKeywordName>Rocket Punch · Damage</style><style=cSub>Each 1% bonus attack speed adds 1% damage to both hits. Each 1% bonus movement speed adds 0.5%. These bonuses add together. Sprinting does not count.</style>",
            ["KEYWORD_SLAM_CONTROL"]="<style=cKeywordName>Seismic Slam · Air Control</style><style=cSub>Strafe or move backward, including diagonally. Holding forward cancels all air steering. You can still turn to aim the shockwave.</style>",
            ["KEYWORD_METEOR_TARGETING"]="<style=cKeywordName>Meteor Strike · Targeting</style><style=cSub>You have 4s to choose a landing spot. Hold Secondary to zoom out. Use Primary or press Special again to confirm. The strike begins automatically when time runs out.</style>",
            ["KEYWORD_METEOR_IMPACT"]="<style=cKeywordName>Meteor Strike · Impact</style><style=cSub>Enemies within 8m take 10000% damage and are slowed by 80%. All other enemies within 25m take 5000% damage and are slowed by 50%. Both slows last 3s. Both zones gain 75% of Rocket Punch’s damage bonus from attack speed and movement speed.</style>",
            ["KEYWORD_EMPOWERED_PUNCH"]="<style=cKeywordName>Empowered Rocket Punch</style><style=cSub>Meteor Strike increases the range and knockback area of your next Rocket Punch. Both hits deal 50% more damage.</style>",
            ["KEYWORD_SUPER_PUNCH"]="<style=cKeywordName>Supercharged Rocket Punch</style><style=cSub>Dash in any direction, even straight up or down. Both hits deal double damage and gain 50 percentage points of critical strike chance.</style>",
            ["KEYWORD_SUPER_SLAM"]="<style=cKeywordName>Supercharged Seismic Slam</style><style=cSub>Leap higher and send a shockwave in all directions. Reduce enemy armor by 50 and slow enemies by 40% for 5s. Repeated hits refresh the duration without stacking.</style>",
            ["KEYWORD_BLOCK_CHARGE"]="<style=cKeywordName>Power Block · Charge</style><style=cSub>Recast or use another skill to stop blocking. At full charge, reload Hand Cannon and recharge both punches 30% faster for 8s. Use the two supercharges independently.</style>",
            ["FULL"]="FULL"
        };
    }
}
