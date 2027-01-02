# Grapple Bound

*You can barely walk or climb, and jumping is out of the question. But hey, at least you've got a pair of highly experimental pitons from the Delta labs.*
*Don't lose them.*

A custom new item and related perk & binding.

## Installing

1. Open your White Knuckle profile in r2modman and install **Grapple Bound** or import the ZIP as a local mod.
2. Make sure BepInEx and [CiCi's Trinket & Binding Framework](https://thunderstore.io/c/white-knuckle/p/CiCisMods/CiCisTrinketAndBindingFramework/) are installed.

## How to get the new Pitons

- Start a new game using the new Grapple Bound binding (via Ci-Ci's binding interface).
- Find them in the Bazaar.

## New Item: Bound Grapple Pitons

- **Hold Grab** to fire and reel yourself in. Just like a normal Grapple Piton.
- **Press Jump** to retrieve fully reeled in/anchored Pitons you are holding. This costs the same stamina as removing an Auto Piton.
- **Grapple with your other hand** to retrieve an anchored Bound Piton in your other hand.
- **1 Second cooldown** after retrieving. Indicator goes red during this period.

Bound pitons have **75% of a regular piton's base range**. They gain more distance from reach upgrades. At normal player size, **+100% additional reach** brings them even with regular pitons. Beyond that, they reach even farther than a normal Grapple Piton.

## New Binding: Grapple Bound

Starts you with a pair of Bound Grapple Pitons, and severely debuffs your other movement abilities.

| Stat | Change |
| --- | ---: |
| Reach | −20% |
| Climb speed | −75% |
| Walk speed | −90% |
| Jump height | −100% |

## New Perk: Bound Piton Infusion

This premium perk only appears if you own at least one Bound Grapple Piton. It gives Bound Grapple Pitons two new abilities: Recall and BlinkShot.

- **Recall** a Bound Grapple Piton mid-flight by tapping the drop key for that hand. This can be done before or after it anchors, as long as you aren't completely reeled in.
- **BlinkShot** is ready when the target indicator flashes green. Release Grab before the piton anchors or reaches maximum range to blink there, gaining some momentum and a brief moment of reduced gravity.
- If there's no room to land, BlinkShot stays charged. A successful BlinkShot reels in the other hand's active grapple, including a regular Grapple Piton.
- **Continue Holding** through impact to reel in normally.
- After a BlinkShot, the Bound Grapple Piton will shut down to recharge.  A red light will indicate the Piton is offline for 5 seconds, and the BlinkShot won't recharge for a full 15 seconds. Audio cues accompany both updates.

## Perk Weights

The Grapple Bound binding will affect perk chances.
- **Piton Enthusiast** is much more likely.
- **Bound Piton Infusion** is extremely likely.
- **Elastic Limbs** and **Arboreal Proportions** are both slightly more likely.

Without Grapple Bound, there are no changes to perk weights.

## Saves and disk revives

The Grapple Bound binding will ensure that, upon a Disk Revive, you always have 2 Bound Grapple Pitons. If you save and quit without both Bound Grapple Pitons, you will not resume with them.

Without the Grapple Bound binding, they follow normal revive rules for Minor Artifacts.

## License

The [MIT License](LICENSE) covers Grapple Bound's original code, documentation, and artwork. Contributions use the same terms. White Knuckle assets and third-party dependencies are excluded.

## Building from source

With the .NET 8 SDK installed, adjust the paths and run this in PowerShell from the repository root.

```powershell
dotnet build GrappleBound.csproj -c Release `
  "-p:GameManagedDir=C:\Games\White Knuckle\White Knuckle_Data\Managed" `
  "-p:BepInExCoreDir=C:\Games\White Knuckle\BepInEx\core" `
  "-p:FrameworkDll=C:\Games\White Knuckle\BepInEx\plugins\TrinketAndBindingFramework\TrinketAndBindingFramework.dll"
```

The mod ZIP and debug symbols are in `bin/Release/netstandard2.1/`.

## Credits

- **Sckurge** for his undying love of Grapple Pitons, and undying hate for Auto-Pitons.
- **Dark Machine Games** for White Knuckle
- **CiCi** for the [Trinket & Binding Framework](https://thunderstore.io/c/white-knuckle/p/CiCisMods/CiCisTrinketAndBindingFramework/)
- **The White Knuckle modding community** for code examples and help

*Core built by Mikel S with AI assistance. Fully tested, refined, and cleaned by hand.*
