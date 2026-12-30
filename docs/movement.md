# Movement, ball and duels since 0.6.0

What was changed, how it compares with 0.5.1, which tests were changed and why, and what is open. All figures come from the same scripts on both versions.

## How it works now

- `Player.cs` says who he is, `Legs.cs` how he moves. The stick says how he wants to be moving. All the grip he has goes into the difference between that and how he is moving, from the next tick on.
  The feet follow: step length, step rate and the planted foot come out of it and never hold it up.
- `Dribble.cs`: the ball rolls free. Only a swinging foot within reach changes that, once in a step, and only when the ball would otherwise not be where the next step needs it.
- `Intent.cs`: what somebody at the controls means where the stick alone does not say it: meeting a pass, going for a loose ball, switching. It only chooses where a man runs. It never decides whether something succeeds.
- `Tackles.cs`: a duel depends on where boot, ball and bodies are and on how fast the two men move against each other.

## Three men under the same thumb (0.6.1)

`Player.Build` runs from -1, light and nimble, to 1, heavy and strong, and is what a man's Strength has over his Agility and Balance. It makes nobody better: a light man answers sooner and gives way in a duel, a heavy one the other way round. Good feet (`Player.Feet`) keep the ball closer. From `Lab -- men`:

| | Winger 0.6.0 | 0.6.1 | Midfielder 0.6.0 | 0.6.1 | Centre-back 0.6.0 | 0.6.1 |
|---|---|---|---|---|---|---|
| From standing: 1 m/s after, ms | 92 | 83 | 92 | 92 | 100 | 133 |
| All of his weight in a new direction after, ms | 25 | 17 | 25 | 25 | 25 | 83 |
| Right angle with the ball at a sprint: half his pace after, ms | 375 | 367 | 367 | 367 | 400 | 450 |
| the same: carried on, m | 2.38 | 2.28 | 2.26 | 2.22 | 2.36 | 2.66 |
| Ball at a sprint, furthest from his hips, m | .83 | .79 | .78 | .79 | .83 | .98 |
| Shoulder to shoulder with an ordinary man for 1 s: pushes him, m | 0 | -.31 | .10 | -.01 | .14 | .25 |

**He fetches the ball that he turns with.** When the stick turns just as he has touched the ball it rolls on without him. `Gather` used to mix the way of the stick with the way to the ball, and out of reach the two could cancel each other: in 6 % of the sharp turns at a jog and 1.5 % at a sprint he followed the ball for seconds. Now he goes for it in full, faster than it rolls, while it is still within a stretched leg. 0 of 3,840 turns take longer than 1.4 s, before 43.

## Compared with 0.5.1

| | 0.5.1 | 0.6.0 |
|---|---|---|
| Sprint with the ball, stick turned 90 degrees: 1 m/s the new way after | 417 ms | 108 ms |
| the same: half his pace the new way after | 758 ms | 442 ms |
| the same: carried on the old way | 3.3 m | 2.3 m |
| the same: hips off his way | 83 degrees | 45 degrees |
| the same: touches in 750 ms | 10 | 3 to 4 |
| From standing: 1 m/s after | 142 ms | 92 ms |
| From standing: 10 m | 2.13 s | 1.82 s |
| Stop from a sprint | 858 ms, 3.5 m | 658 ms, 2.6 m |
| Receiving with the stick turned away early | 0 % | 100 % |
| Tap pass, shot: from the press to the ball | 125, 275 ms | 125, 275 ms |
| Matches of 2 x 3 minutes: goals | 0.81 | 1.5 |
| without a goal | 49 % | 23 % |
| shots | 8.0 | 11.2 |
| dribbles | 1.8 | 8.5 |

He stops, cuts and sets off quicker than real players: a professional needs 4 to 6 m to stop from a sprint. That is a choice for the controls. The limit is twice his own weight, which nobody exceeds.

## Tests that were changed

New: `Response.cs`, 28 tests of what somebody at the controls feels. It asks separately whether he is answered at once and how long the turn takes. None of its limits may be slower than 0.5.1.

| Test | What happened | Why |
|---|---|---|
| `Body.ASprintFadesAsTheForceDoes` | replaced by `NobodyOutrunsTheFastestMenThereHaveBeen` and `HisPushFadesAsHeGetsFaster` | It fixed the push at 6.8 to 7.9 m/s2 and 10 m at 1.95 to 2.25 s. Now nobody, not even at 99, beats Bolt's 1.74 s, and nobody is slower than a professional. The old quick limit is gone on purpose. |
| `Body.StoppingFromASprintTakesSeveralMetres` | replaced by `NobodyStopsDeadAndEverybodyStops` | It asked for 3.8 to 6.5 m. **This is looser than before**: 2.6 m would have failed. The new limits are twice his weight and more than one step. |
| `Body.NoOneEverPushesHarderThanHisStudsHold` | limit 11 m/s2 became 2 g, now also with men who are 99 at everything | **Looser.** 2 g is what athletes reach at the peak of a cut. |
| `Tackling.TakingAManOn` | bands around the last measured counts removed | They were moved after every change and proved nothing. Now 40 to 65 % of attempts to go round a man succeed (45 to 55 % in the big leagues) and running at him does clearly worse. |
| `Tackling.AManIsBeaten...`, the feint | the player who presses now goes for goal once he is clear | He used to run on towards the touchline for three seconds. Limits unchanged. |
| `Tackling.AngleAndMoment...` | overall 38 to 60 % replaced by 50 to 80 % of the tackles that meet a man with the ball and are not made through his back | The old figure counted presses for which the ball was already gone. By that count it is 30 % now and was 41 %. |
| `Tackling.AStandingTackle...` | upper limit 95 % became 99 % | **Looser.** It had no source. Against a man who stands still and does nothing it is 96 %. |
| `Keeping.AKeeperComesOut...` | looks at how far he came and not at where he ended | He gives ground again as the attacker runs at him. |
| `Dribbling.ASharpTurn...` | compares men of the same pace | A faster man has more to turn. |
| `Realism.GoalsGrow...` | aim .1575 became .28 goals a minute | The old aim made half of the short matches goalless. The new one is that of real football at twice five minutes. |
| `Determinism` | fingerprints renewed | Play changed on purpose. |
| Scenario `Markers` | looks at 300 moments instead of 60 | 60 were two kicks. |

What is still open stands in [PROGRESS.md](../PROGRESS.md).
