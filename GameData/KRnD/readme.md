# KRnD: Kerbal Research & Development

## Introduction

*Kerbal Research & Development* (or KRnD) is a mod for [Kerbal Space Program](https://kerbalspaceprogram.com), which aims at giving the player a more interesting end-game experience. With this mod you can spend science-points to improve the stats of unlocked parts such as the mass or engine-efficiency, giving you a good reason to bring back every single last bit of science from your deep-space missions that you can.

![KRnD](http://i.imgur.com/IFZ3Tvn.png)

## Experiment research

Select a part with a stock science experiment in the editor to research **Experiment Yield** or **Lab Data Yield** for that size. Experiment Yield increases the science data in newly generated reports, subject to the usual science cap and transmission fraction. Lab Data Yield increases the value of a new report when sent to a lab. Research applies when the experiment generates the report.

## Requirements

+ [Module Manager](https://github.com/sarbian/ModuleManager)

## Install or update

Merge the repository's `GameData/KRnD` directory into your KSP installation's `GameData/KRnD`, then place the compiled `KRnD.dll` in `GameData/KRnD/Plugins`. The install ZIP already includes the DLL in that location. [GitHub releases](https://github.com/Kyouryoku8/KRnDExpanded/releases)

Preserve unrelated user-created config files when merging. KRnD's install files are all under `GameData/KRnD`, so the merge leaves RemoteTech, SCANsat, and RealChute files untouched.

## Status 

Licensed under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0)

At the moment you can improve the following stats::
+ Dry mass of all parts (reduced mass of a part when empty)
+ Atmospheric or vacuum ISP of Engines (improving their fuel efficiency)
+ Fuel flow of Engines and RCS-Thrusters (increasing their thrust)
+ Torque of reaction wheels
+ Charge rate of solar panels
+ Crash tolerance of landing legs
+ Battery capacity
+ Efficiency of Generators (eg RTGs)
+ Efficiency of Resource Converters
+ Deployment-speed for Parachutes
+ Maximum internal- and skin-temperature
+ Fuel pressure (capacity of fuel tanks)

Please note that this mod is not 100% compatible with other mods which modify parts at runtime (eg TweakScale or FuelSwitch).

If you have any problems with this mod or would like to suggest an improvement, please go to the official [forum thread](http://forum.kerbalspaceprogram.com/index.php?/topic/128204-105-kerbal-research-development/) or open a new ticket on [Github](https://github.com/mmoench/KRnD).
