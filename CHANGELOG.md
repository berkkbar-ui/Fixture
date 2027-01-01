# Scores changelog

Up to version 0.4.4 the game was called Football Kick Off, and up to 0.5.1 Fixture.

## 0.6.3

- Choose help reaching the ball independently of help aiming kicks. Steer across an incoming pass, take a softer touch with a small stick movement or sprint away to leave it.
- Chipped through balls account for space beyond the runner. The receiver indicator uses the selected type of kick.
- Full-backs check the outside lane and midfielders offer a pass back from the byline. Managers weigh fatigue, bookings, score, time and the players on the bench before making a change.
- A headed attempt can count without a queued shot. Claiming a cross or gathering a parry a second time gives no extra save.
- Practise receiving, turning and passing with optional defensive pressure. Repeat the starting layout with D-pad left or 2. See the [controls](docs/guide.md#practice).
- Goalkeepers set their palms against a hard shot and turn it away.
- The radar makes way for a player under it. Long position labels have more room and the ball has more contrast at a distance.
- Online play requires protocol 24 on both sides.

## 0.6.2

### The practice pitch
- *Practice* on the first page: you, two team-mates to pass to, a goalkeeper to beat and as many balls as you want. No clock, no whistle, nobody tires. A new ball lies at your feet a moment after the last one went in or out, or at once with D-pad down (3). You play with your club, at the hour that you have chosen.

### The match
- He takes the foot that the angle asks for: to the left the inside of the right one, to the right the left one, and for a ball beside him the one that is there. Before, a right-footed man played 7 of 10 passes to his right with the right foot all the same, bent round himself. His better foot has the say when he plays straight ahead, and at a shot a little further to either side.
- The referee waits longer before he forgets a foul. If you lose the ball within two and a half seconds, or it goes out, play goes back to where you were fouled, before only within .8. A shot or fifteen metres gained use the advantage up.
- He waves play on only if you have the ball and most of the other side is behind you. Before, two fouls in three were waved on, now fewer than half.
- The four levels are four different opponents. Beginners look twice before they play, lose their man and let you come. Amateurs do all of that less. Professionals miss a man behind them now and then. The world class hunt you as soon as you have the ball outside their own third, and know what a lost ball costs: before, they had it less often than professionals. Legs, reactions and luck are the same on all of them. A program that plays like an ordinary person wins 43 of 100 matches against beginners, before 18, has an even match with amateurs, and loses 75 against the world class, before 49.
- The referee books about every seventh foul, as real ones do, before every fourteenth.
- The ball goes where it is meant to go. Passes, first touches and touches of a dribble stray about a quarter less, shots a tenth, and good feet make more of a difference.
- A tackle reaches as far as a leg. Its miss could make the leg longer, and balls were won from up to 2.8 m away.
- Nobody knows any more where a high ball drops from your chest or thigh before he has seen it. Defenders went for the new place in the same hundredth of a second. You keep more of them without touching the stick, above all of chipped ones.
- Not compatible online with 0.6.1: both need the same version.

### Keyboard
- Keys go by where they lie and no longer by what the layout has there. On a French keyboard the keys for running lay all over the place, and the orders on 1 to 4 did nothing. Keys of your own choice move along, and the game shows what is written on your keyboard.
- With two players at one keyboard, the sprint of the first took the number pad away from the second: with Shift held its 8 was an arrow, which made his man run instead of playing a through ball.
- The number pad works without Num Lock, and its Enter is Enter in the menus.
- On a Mac, Control, Command and F switches between full screen and window, because macOS keeps F11 for itself.

### Faces and light
- Every face is that of the man in the photograph again. All heads had been given one sculpted jaw, chin and brow, up to 11 mm narrower than the man's own, and 17 of them had the photograph of one man on the bones of another, up to 70 % of the way. The sculpture now only makes the lids, the ears and the back of the head.
- 36 heads instead of 33 for the 72 men of the four clubs, 18 in each. Every head is worn twice, never in the same club and never by two men who begin a match between Montblau and Torr. The library has 21 men of that age, so 15 photographs are used twice, with other hair, brows, beard, skull and chin, and never in one club.
- Skulls, chins and necks after measurements of real men of that age (docs/realism.md). Each head differs from the average as one real man does, necks are slimmer, and there is a hollow between the lower lip and the chin.
- Profiles: round skulls instead of ones with corners, no chin falls behind the lips, no beak of a nose, no double chin, and no cords in the necks.
- Shoulders are 4 % wider and stay level, chests and upper arms are stronger.
- Eyes have light in them: an iris glows on the side away from the lamp, brown is no longer black, and the white is white.
- Faces are balanced: the eyes lie halfway between crown and chin, foreheads are 12 mm shorter, none is compact or drawn out, and no ear stands off.
- Beards have the colour of the hair: a blond man had a violet one. Seventeen more men have stubble or a short beard, drawn hair by hair where and as densely as it grows.
- Thin brows can be seen from the stand, and no jaw has an edge drawn along it.
- Necks grow out of each man's own jaw, with an angle under the chin. Everybody had one and the same neck, faded into his face.
- Nobody of 25 looks 45: bags under the eyes and folds beside the mouth are softer, in the shape as well as in the picture. Dark hair has no orange rim in the sun any more.
- Online, whoever left first after the last whistle could take the last moments of the match from the other one, who then saw it as broken off.
- Three of the heads had bald patches with dots around them, because their fair hair had been taken for skin. They have all of it now, and no hairline has grey dots any more.
- Lips are closed at rest: they stood a millimetre or two apart and showed teeth. Cheeks, noses and ears have some blood in them, and skin lets a little more light through.
- People get some light back from the bright side of the ground, as in a real stadium. Faces and dark shirts in the shade keep their shape.
- Older graphics cards without Vulkan, Direct3D 12 or Metal had a picture with eyes like black holes and a pitch that lay in the shade from end to end. Now the sun shines there as well, colours are natural and edges are smooth.

### Smoother
- After a picture that came late the match jumped by up to 8 ms, which is 25 cm of a hard shot. It no longer does.
- With fewer points than the screen has, and always on *Low*, the picture is drawn a quarter crisper.
- *Automatic* resolution goes by the slow pictures and not by the usual one, so it also helps a graphics card that is only now and then too slow. If the smallest size is not enough, the picture quality goes down by a step, and the game says so.
- The game is compiled before it ships and not while you play the first minutes. The slowest pictures take about a fifth less of the processor's time.

### Systems
- On Linux the game started only where the library ICU was installed, and ended at once everywhere else. It no longer needs it.
- Numbers have a point in every language of the system. Some had a comma.
- The Mac version needs macOS 15. Macs with macOS 14 stay with 0.6.1.

### Under the hood
- A new check, `Mash`, presses anything anywhere: on the practice pitch too, keys, two gamepads that come and go, the mouse, in every menu and stage of a match. `Adaptive` checks the resolution against invented graphics cards. And for the first time a check looks at pixels: `tools/pictures.py` draws a match and a face with both renderers in every build, and finds black, burnt and shaded pictures.

## 0.6.1

### Control
- Holding a kick no longer throws your man about. For as long as the button was down his body began the kick anew each hundredth of a second, so that he could turn over in the air or lie on the grass, and now and then the match ended with "Something went wrong".
- A man no longer runs after his own ball. When the stick turned just as he had touched it, he could follow it for four seconds and nine metres without getting there, in one of sixteen sharp turns at a jog. Now he fetches it and turns.
- Three men, three feelings. Every man has a build. A light winger sets off sooner and is easily leaned on, a centre-back needs a moment to get his weight behind a new direction and does not give way, and a midfielder with good feet has the ball closest.
- Acceleration and Agility count for more.
- If you touch nothing after a pass, your man puts his body between the ball and an opponent on his way, and steps away from him. Of high passes he keeps 78 of 100 for the first second, before 61, and of through balls 90, before 67. The first push on the stick ends it.
- The stick goes from a walk to a run without a jump, and a worn one that no longer reaches its edge still gives full pace.
- The computer slides for a loose ball that it would lose on foot. It could not before, because of a mistake. The better the level, the sooner it sees the chance, and World Class now makes better chances than Professional.

### Bodies
- Knees keep the pace at which they turn: 4 snaps a player and minute instead of 19.
- Walking is new. Every foot has steps of its own, planned for where the body is about to be, and stands still until the other one is down. Both feet are in the air for 2 % of the time, before 19, boots slide a third less often, and he walks upright instead of with bent knees.
- Feet and ankles. A shin could lean 59 degrees over a boot that stood flat, and a sole tilt by 55. Now ankles bend as far as a man's and no further, and the heel comes up over the toes when he pushes off.
- Men stand up straight. After every cut they squatted for a moment, at a sprint their knees stayed bent, and in turns, skids and side steps they hung over to one side like posts. Now the weight is over the feet: a man at rest leans 8 degrees or less in 19 moments out of 20, before 12, and in a bend 9, before 15.
- Arms hang by the side of whoever has nothing to do with them, hands are a tenth smaller with fuller fingers, and runners close them.
- Fewer limbs go through each other. An arm is in its own trunk or thigh for 0.4 % of the time, before 6.7 %, and one leg in the other for 0.4 %, before 2.1 %. A foot comes down beside the other one and not on it.
- Heads and faces are a tenth larger. They were as large as in life and looked small over a loose shirt. Jaws have an edge from the ear to the chin, and necks have muscles, an Adam's apple and a base that meets the collar.
- Builds are leaner, and hips, shoulders and eyes stay level in a run. Necks stand under the heads: they leaned up to 13 degrees to a side.
- Legs of footballers: kneecaps with hollows beside them, full calves, slim ankles, and socks that lie on the leg with a level edge.
- No more somersault after a goal: he landed bent double. That scorer leaps now.
- Long sleeves are long sleeves. Goalkeepers and one in four of the others wear a shirt that is cut and falls that way, instead of a short one over painted arms.

### Over the match
- A new score: one flat strip with the clock, a block of each club's colour and the goals on white, about half the size of before. Advantage and added time come out beside it.
- The way of a pass and the place in the goal are no longer shown while you aim. *Aiming guide* in the settings brings them back, drawn anew: a few strokes along the first metres and four corners in the goal.
- The strength of a kick stands at the feet of your man, where it hides nobody, and stays for a moment after you let go.
- Your man stands in a crescent that is open where your stick points. The ring under the man of the next switch is gone, and a team-mate only has one while you hold a pass.
- Your man's name comes when it says something and goes again. Buttons are shown the first three times.
- Scorers, cards and changes stand on the picture itself, without a box. The last replay of a goal comes from in the goal, from behind the byline or from low beside it.
- New settings: *Match display* with Everything, Balanced and Minimal, and *Player marker* in three colours. Two players at one screen have numbers over their heads.

### Picture
- On *Low* and *Medium* shadows are smooth. Before, a pattern of dots lay over skin, shirts and grass like a net.
- Boards, faces and the crowd are sharper further away, edges on *Medium* are cleaner, and colours have a little more depth.

### Menus
- All pages are new, and the old ones are gone. The first page has everything about a match in one view over the stadium: who plays whom, *Kick off*, where the cursor already stands, both line-ups, and a row of tiles.
- Pressing a tile shows its choices in the same place. You see each one in the picture before you take it.
- The settings are one list. A opens a value and confirms it, B leaves it as it was. The mouse wheel goes through the list.
- Pause, half time and full time show the match in the same way: the score, the line of its time with goals and cards, and the figures.
- Colour belongs to the clubs, and everything else is black, white and grey.
- Small crests are smooth.

### Under the hood
- A computer that stutters no longer throws a leg through the picture or ends a match with an error. It could happen online above all, where pictures come unevenly. A new check plays matches that way.
- The graphics over a match take a fifth of the processor's time and leave a thirtieth of the garbage. docs/design.md says how they are made.
- Not compatible online with 0.6.0: both need the same version.

## 0.6.0

### Scores
- The game is called Scores and has a new icon, a new start and calmer pages. Settings and teams from Fixture carry over.
- Four new clubs, Montblau, Torrenera, Sturmhafen and Valdoro, with new crests, kits and names. The players keep their stats.

### Movement and the ball
- A new direction counts from the next hundredth of a second. With the ball at a sprint and the stick turned by a right angle he runs the new way after 108 ms; in 0.5.1 it took 417. He is carried 2.3 m on instead of 3.3.
- He runs where he faces. His hips are at most 45 to 60 degrees off his way at a run, before 83.
- A dribble is made of steps: a foot plays the ball while it swings, once, and only when the ball would otherwise not be where he needs it. Four touches in a turn that used to take ten.
- Nobody plays a ball that no leg of his reaches. While he drew his leg back for a kick he could nudge one from up to 2.4 m away.
- A ball pushed on past a man goes as far as your own legs can follow it.

### Receiving and control
- A pass reaches you wherever the stick points: it says what you do next and no longer takes your man off the ball. Sprint away from its line for a seventh of a second and he lets it go.
- A man who waits for the ball stands still or comes to it. He does not sway.
- Switching goes to whoever can be in the way first, and control goes over by itself when your man is out of it. A press that crosses with that keeps the man you have just got, and you are never handed a man in the middle of a kick of his own.
- Moves can be cut short once the ball is on its way out of them.

### Duels and keepers
- What makes a tackle hard is how fast two men move against each other, and not how fast one of them runs. Nobody answers a sudden push within a fifth of a second, and nobody meets a ball that flies past to the hundredth.
- The computer takes men on: some eight dribbles a match instead of two.
- Keepers go across in side-steps and dive for what they cannot step behind. They stop as much as before.

### Matches
- A match of twice five minutes brings as many goals as a real one, about 2.8, and the other lengths as many a minute. Of the matches of twice three minutes 49 of 100 ended without a goal, now 23.
- A drawn match ends as a draw. Extra time and penalties are a setting. Online there is still always a winner.

### Picture
- New bodies, heads, hands, boots and gloves. Shirts and shorts are cut and draped as cloth and move with the arms and legs. Standing, walking and running are new recordings.
- The grass is green in the sun, in the shade and under the floodlights. It mirrored a colourless sky, which laid a grey film over it at a flat angle and in the shade of the stands. The bare earth in front of the goals and on the spots is gone.
- Pitch and sky from photographs, new light for three hours of the day, a darker crowd with flags and people at work beside the pitch.
- The boot goes to the ball with the step that the match has him in, and swinging legs have weight.
- The High camera hangs inside the opening of the roof. In the new stadium it had looked at the roof from above.
- A rare crash while a match was loaded is mended: .NET could throw away a table that the engine was still reading.

### Known
- docs/movement.md lists what is open and every test that was changed, with reasons.
- Results of matches change. Both players of an online match need this version (protocol 21).
- tools/known.txt names the checks that this version does not pass. Their limits are unchanged, and everything else has to pass.

## 0.5.1

### On a controller, from the first page to the last
- The gamepad has the Classic layout of FIFA and FC. Directions only move the choice in a menu, A opens it, B goes back, LB and RB turn the page. A page lists every button, with the signs of the gamepad in your hands.
- Many controls are gone because one stick and one button do the same: shirt pulling, dummies, the ball roll, double presses other than the low shot, the run-up and the bend on the right stick, taking over a man in the box, and walls that creep or charge.
- Help with passes is On or Off. Your setting comes along: Manual becomes Off, the other two become On.

### Aiming
- What you point at is shown while you hold the button: the way of the ball as a strip on the grass, a ring where it comes down, the man who gets it, and for a shot the part of the goal it can end up in. The match itself works it out, so what you see is what happens.
- Free kicks, corners, penalties, throw-ins and goal kicks are aimed with a mark and the left stick alone. Until the ball is struck the stick still counts.
- Whoever presses pass while the ball has run ahead of him runs to it and plays it. Before, he could follow the stick and leave the ball lying.
- Of two men in the same direction the one is meant whom the ball gets to. In open play a through ball reaches your man in 64 of 100 cases (0.5.0: 62), and 20 go to an opponent (23). Of lofted passes 17 do (13).
- Lofted passes rise a little steeper and come down softer.

### Match play
- A person and the computer play by one set of rules: the same power, scatter, reach and reaction. The levels differ only in what the computer sees, how well it stands, what it dares and how calm it stays under pressure. The better the level, the earlier it steps into the way of a pass. There are no delays and no boosts.
- Duels follow from where the boot, the ball and the two bodies are, with only a little scatter in where the ball goes from there. Defenders notice a change of direction a moment late, a feint takes them the wrong way, and somebody who keeps the ball close is contained before he is challenged. A keeper who holds the ball cannot be tackled.
- The ball stays within a stride at a jog and runs a little further ahead at a sprint. You knock it far ahead only when you ask for it.
- A receiver without an order puts his body between the ball and somebody who runs at him.
- Dribbling, heading, long shots, reactions, balance, curve, free kicks and standing tackles make a clearer difference between a good and a poor player.
- A shot misses by an angle: goals from far out are rare, and the computer waits for a chance inside the box more often.
- Goalkeepers correct themselves while they watch a shot. Before, they kept to their first impression however long the ball was in the air, and too many shots from far out went in.
- The computer's goalkeeper reads a penalty from the body of the taker, turned towards his corner as he begins to swing. Before, he could know where you were aiming. Whoever changes his mind late now sends him the wrong way.
- Nobody is put somewhere while you watch: a taker who cannot get at the ball takes a spare one, and a keeper steps out of his goal by himself. Both used to jump into place in rare cases.
- Results of matches change, and both players of an online match need this version.

### Fair to both
- Neither side has an advantage from being home or away, from the end it plays towards, from the order of the team sheet, or from being played by a person or the computer. Two sides that swap their names or their ends now play the same match the other way round, to the last bit. Before, one side was always first in every tick: it struck before the other could tackle and took loose balls that both had reached.
- A coin decides who takes the first penalty of a shoot-out. It was always the home side.
- All formations are worth about the same: each gets 47 to 54 % of the chances against the others. While this version was made, the 4-2-3-1 got 40 and the 3-5-2 and 3-4-3 up to 58.
- Union is closer to the other clubs. Four of its players lost a point or three where they were best.
- Good players still win more, but a star side no longer runs away with it: beyond a rating of 90 and below 60 each point counts for less.

### By the laws
- Offside is still given when the ball comes back from the post, the keeper or a defender who blocks it. In our tests about one goal in sixty was scored that way.
- Whoever takes a free kick, corner, throw-in, goal kick or penalty may not touch the ball again before somebody else has.
- The referee books a foul for its force, how fast the tackler comes into the other man, and no longer every slide from behind. About one foul in five brings a card, and in real leagues it is between one in five and one in seven.

### Less like a machine
- The computer finds runners more naturally: passes no longer go to where a sprinting man might be a second later, but to where he can still change his mind. Nine passes out of ten to a man in the open arrive.
- Forwards with a feeling for space run in behind clearly more often, and good penalty takers place the ball clearly closer to the post.
- The expected goals on the page of statistics now say what the chances really bring in this game.

### Movement and pictures
- Touches with the inside, the outside and the laces, new tackles, falls and jumps over a sliding man. Boots stand still on the grass, and joints snap less often than in 0.5.0 (about 8 instead of 12 times a player and minute). Arms have weight: a push or a gesture no longer throws them from one picture to the next.
- For every throw-in, corner and goal kick the ball is fetched and picked up. It no longer floats or jumps into place.
- Standing grass around a camera close to the ground, shirts that crease, and skin that is not of one colour.
- The picture follows the simulation after 8 ms and no longer after 42.

### Safe and steady
- The game no longer ends by itself on a machine with too much to do. The engine threw away the volume of a sound while its own thread could still be reading it. The game now waits for that thread at the beginning of each picture.
- An online match is closed to everybody without its code. Up to and including 0.5.0 Epic's service listed open matches to whoever asked it. The codes can no longer be guessed from earlier ones.
- Somebody who floods you with packets, or sends spoilt ones, no longer slows your game down. Whatever goes wrong in Epic's service is reported and does not end the game.
- A settings file from somebody else can only change settings. The engine would have run programs hidden in it.
- A full disk no longer matters when a match that came apart is written down, and only the last five of these files are kept.
- The match takes a little more than half as much of the processor as before.

### Systems
- macOS only on Apple Silicon. Macs with an Intel processor stay with 0.5.0.
- The Mac version needs macOS 14 and says so. 0.5.0 promised macOS 12, but parts of it are not made for 12 and 13.

## 0.5.0

### A new name and a new face
- The game is called Fixture. Its mark is a piece of pitch: the centre circle, the halfway line and the spot. Your settings come along from the old version.
- Every page, the match display and the graphics are new: the live stadium, darkened or out of focus, with white type on it and light glass over it. The only tint is grass green. Other colours belong to the clubs, the cards and what is good or bad.
- The first page is the next fixture in large type, your captain, and one bar with what there is to do. The same bar stands at the top of every other page.
- The change to a replay is two halves of a pitch that meet at the halfway line, green, or in the colour of the club that scored with its crest on the spot.
- The radar steps back when the ball is under it.
- The picture fills screens of every shape. On anything but 16:9, as on most laptops and wide monitors, there were black bars.
- The picture takes less work: on High less than half as much as before, on Medium a quarter to four tenths less, on Low a tenth to a fifth less. This was measured on machines that draw without a graphics card. A player in the wide picture throws his shadow from a simpler body, and close up he is drawn as before. High smooths edges a little less than it did: that is now Ultra, a new level above it.
- A new setting, Resolution. Automatic draws the stadium a little less sharp only while the graphics card cannot keep up. The writing stays sharp.
- "Extra time" stays on display through stoppages, and signs no longer lie on top of each other: the list of penalties and red cards, the replay sign and the frame rate, an order and the offer of a change.

### Movement
- Shots, passes, volleys and headers are made anew. The standing leg stretches through the kick, the kicking knee snaps straight, and a header is a jump with an arched back and not a fold.
- First touches and chest control with bent arms and a soft knee. Players walk and jog on straighter legs.
- Two players no longer run through each other: they meet shoulder to shoulder.

### Match play
- A kick begins when you press, and you can still change your mind: aim, power, finesse, a low shot and a fake count until the boot is at the ball.
- High and bouncing balls from the opponent are headed and volleyed again.
- A defender tackles while the other side's pass is travelling. A tap that cannot be played yet dies, instead of coming back later as something else.
- A cut starts the new way at once. A player who has turned to face the stick is not still running the old way.
- A through ball looks for a man running in behind. Any other reception lets the stick bend the run more than before.
- The computer's shots are a little more accurate from Amateur up, so that matches have as many goals as before.
- The clock of each half starts when the ball is kicked, and no longer jumps to 00:25.
- A tap on a button counts even if the picture stutters.
- Until the first kick of a match the main buttons are shown.
- After a restart, a kick that was waiting is dropped. Until the dead ball is struck, nobody presses the taker.
- Results of matches change, and both players of an online match need this version.

## 0.4.4

### Match play
- A person can close down and tackle on every level. The computer still chooses the same pass or shot, after a reaction that is longer on a lower level.
- Passes leave the foot with less pace, and a very long ball is played only when there is a reason. He does not shoot with his back to the goal.
- A through ball is played to a man going in behind the last defender, not to anyone who happens to be jogging forward.
- Keepers save fewer clean shots, most of all on Beginner and Amateur.
- Results of matches change, and both players of an online match need this version.

## 0.4.3

### Fixed
- One press of a pass button plays one pass. In 0.4.2 the man who received it often played it straight on with the same press.
- Matches are those of 0.4.2, and the two versions can play each other online.

## 0.4.2

### Match play
- The computer closes you down, tackles, doubles up and cuts out passes, more so at every level up.
- Tackles from the front win the ball more often and leave it at your feet. There are fewer fouls and far fewer cards.
- The referee does not blow while a shot is in the air or an attack is on, and play really stops for a foul, an offside and a card.
- Keepers save about as many shots from inside and outside their area as real ones do, and more at higher levels.
- Sharp turns with a planted foot, at a jog and at a sprint. Good dribblers turn clearly faster than poor ones.
- Passes go to the man you mean more often, travel faster and leave the foot sooner after the button. A pass that finds nobody runs out where you sent it and not across the pitch.
- An empty goal is no longer missed from close range, and who takes a pass takes it away from his opponent.
- The ball slides, then rolls, and only moves when something touches it: the body goes to the ball.
- Goal kicks, throw-ins and free kicks far from goal are taken sooner.
- Results are not those of 0.4.1 with the same buttons, and both players of an online match need the same version.

### Presentation
- Every page and the match display look like the home screen.
- Recorded sounds with several takes each, and a crowd in layers. The commentary is gone.

### Fixed
- A grey sliver inside the collar in close-ups.
- Showing a substitute in a replay no longer disturbs the live picture.

## 0.4.1

### Match play
- The team can be changed during a match: formation, places, roles and plan at once, and five of seven substitutes when the ball is out of play. When somebody is tired the game offers a change that one press accepts. The computer changes its own team too.
- Six formations instead of three: 4-2-3-1, 5-3-2 and 3-4-3 are new. Every club has a bench of seven.
- Standing and sliding tackles are two different things. A standing tackle takes one step and leaves him on his legs, a slide reaches further and leaves whoever misses on the grass. The button for one never gives the other.
- Whoever wins a tackle or cuts out a pass more often has the ball at his feet afterwards.
- Passes find their man better, because he comes to meet the ball. Help with shots depends on how well the player shoots.
- The computer walks and jogs when there is no need to sprint, reads passes a little later at lower levels, passes backwards when the way forward is shut, plays fewer pointless through balls and high balls, and makes more runs.
- The referee waits for the advantage and says so, shows a card afterwards if one was due, runs the diagonal and points the way of a free kick. The assistants raise their flags.
- The four clubs are closer to each other: each scores 45 to 55 % of the goals against the other three. Good movers run in behind more often, and good readers of the game cut out more passes.
- Results are therefore not those of 0.4.0 with the same buttons, and both players of an online match need 0.4.1.

### Presentation
- New players: 33 heads with skin, hair and ears from photographs instead of twelve drawn ones, on new bodies, necks and shoulders with measured proportions. Everybody on the pitch has a face of his own, the substitutes as well.
- A new home screen in dark tones and the green of grass, with the captain of your club beside it. New menus over the lit stadium, with a team page that shows the pitch, the bench and the figures of a player in one picture. New score, goal and card displays, a map with more contrast, and a marker under the player one steers that shows his direction and his power.
- A new match camera travels with the play and shows more of the pitch. The fixed one of 0.4.0 is still there as "Television".
- Walks and runs from livelier recordings, and four ways of carrying oneself. Players point, call for the ball, clap, and rest with their hands on their hips or knees. Six celebrations: a slide on the knees, a somersault, a pirouette, a leap, a hand to the ear, and arms to the sky.
- Shirts and shorts are cut looser and fold more deeply. The crowd is calmer and wears more of its club's colours.
- The commentator knows the substitutes' names, announces changes and has more to say about goals.

### Fixed
- Gestures could differ between the picture and its replay after an online match had corrected itself.
- The replay of a goal named and showed whoever had come on for the scorer in the meantime.
- Online, a line that failed in one direction for about a second ended the match for good. Gaps of five seconds are bridged now.
- Online, several orders given to the team in a row could get lost on a slow line, and a substitution could take off the wrong man.

## 0.4.0

### Match play
- Controls follow the FC and FIFA series: finesse, power, low and chipped shots, driven and lofted through balls, pass and go, fake shots, feints, rolls, stepovers, drag backs and spins, contain, second-man press and calling out the keeper.
- Halves last 3, 4, 5 or 6 minutes, with about 0.9, 1.2, 1.6 and 1.9 goals a match between two computer sides at Professional.
- Players keep their stats from match to match. Each has 29 detailed stats, or 12 for a goalkeeper, a rating for each position, a role and up to two special strengths, and the four clubs play four kinds of football. They used to get random abilities at every kick-off.
- Free kicks, corners and penalties have an aim, a run-up and a chosen flight. The wall jumps or creeps, a marker shows where a cross lands, and the taker can call a man short.
- The D-pad sets the mentality and quick tactics: offside trap, team press, swapped wings, a centre-back forward, counter-attack, possession, high pressure and long ball. The computer uses them by score and minute.
- New on the ball: long touches, dummies, a team-mate called short, fake crosses, and driven, threaded, bouncing and early balls. New without it: pulling a shirt and getting up early from a slide.
- The ball's drag falls to little more than a third between 10 and 18 m/s, as in wind tunnels. Spin bends and dips it and costs it pace, and bounces trade spin for pace.
- Legs follow a force-velocity curve and hold only so much grip, so sprints, stops and turns match measured footballers. A foot touches the ball only while it swings through, never while it carries the weight.
- A power shot has twice the backswing of a normal one, flies at least 15 % faster, strays further and can be stopped while the leg is drawn back. From 18 m it scores as often as a normal shot. A second press keeps any shot down in the same way.
- A marker shows where a free kick or penalty is heading and how far it may stray. It grows with power and, at a penalty, when the button is held too long. Dots show the first third of a free kick's way.
- Shots from long range give up accuracy: about 4 % of those from beyond 22 m go in.
- Goalkeepers set themselves by the angle, come out to a lone attacker, stand up or go down at his feet, jump on the spot and dive with a reach and speed that fit their build.
- Defenders clear the ball out of the box, and more blocked shots and crosses go behind, so there is about a third more corners.
- The four levels are even steps: each scores about 60 % of the goals against the one below. After a match won or lost by two goals the game offers the next one.
- A card is announced even when play goes on for the advantage.
- A tackle is a duel decided by timing, angle, pace and strength. Shoulders push, and hard contact makes players stumble.
- The computer counter-attacks, presses after losing the ball, takes defenders on, overlaps, shares out marking and varies its shots.
- Computer players ease into and out of their runs, jog when there is no hurry and keep their eyes on the ball while they adjust their position.
- Home and away, the three formations and all four half lengths are balanced over hundreds of matches. 4-3-3 used to score 37 % of the goals against 4-4-2.

### Online play
- Two people play against each other over the internet, on any mix of Windows, macOS and Linux. One opens a match and passes on its code of five letters and figures, the other enters it. No account is needed, and neither side sees the other's address.
- Each side plays at once and corrects itself when the other's buttons arrive, without anybody jumping in the picture. A display shows the time there and back. If the other one leaves or his line fails, the computer plays on for him. Afterwards the same two can play again.
- When both choose the same club, the visitors wear its change colours.

### Presentation
- Twelve new footballers with their own faces, builds and heights of 1.75 to 1.92 m, moved by motion capture: gaits, kicks, headers, dives, skills and celebrations. The foot that carries the weight stays where it was set down, and the body leans and turns with inertia. Men push off low from a standstill, brake side on or square, lean into bends, and no two run quite alike. Shots, tackles and falls each have three or more forms, and whoever goes down gets up the way people do. Shoulders lean on each other, a knock sends the upper body the way it came from while the legs run on, and a goalkeeper pushes off, stretches and lands in free fall. A movement that interrupts another carries its speed over, knees and elbows bend only the way joints do, and the boot meets the ball.
- Twelve faces built from the statistics of scanned heads and from published measurements of young men, so that they differ as real people do. Skin whose colour is worked out from pigment and blood, hair in locks or curls, eyebrows and beards drawn hair by hair, eyes that follow the ball, blinking, effort, joy and grief. Kits with crests, numbers and names, draped shorts, knitted socks, sweat and grass stains. Matches in the afternoon, the evening or under floodlights.
- New stadium, pitch, kits, ball, nets, crowd, light and sound.
- Walk-out, line-ups, stadium flyover, replays from several angles, cards, set-piece cameras, half-time and full-time statistics.
- A commentator speaks about goals, saves, misses, cards and the score, names the players on the ball and never says the same thing twice in a match. His voice is made by a computer.
- The pitch shows tufts and thin places from the stand too, and its mowing bands turn light and dark with the side one looks from.
- The stands sing for their club, groan, jeer, applaud and roar, each at its own reason. Those near a scorer jump up and crowd towards him, and his team-mates run to him from all sides and reach him before the replays begin. Opponents make way.
- Team-mates put their hands on each other's shoulders around the scorer instead of reaching through him.
- The television camera stands where UEFA wants it, on the halfway line and about 15 degrees above the centre spot, and only turns.
- The grass throws light back up into the shade, the stadium shows in the ball and the boots, and a thin haze hangs under the floodlights.
- The whistle blows once for a stop, twice for the break and three times for the end. Kicks, whistle, post and net are heard from where they happen and echo from the stands. A gamepad shakes at shots, tackles, the post and goals.
- Coaches and substitutes in tracksuits at the touchline, who fold their arms, point, rise for a goal and suffer after a miss.
- A crowd of men and women from 18 to 70, drawn at four times the resolution.
- Four cameras, television, close, high and behind the goal, each with its height and zoom.
- Close-ups at fouls, offsides, missed chances and saves. Half-time and full time show the best moments again.
- A squad screen with every stat of every player, where players change places and roles. The line-ups show positions and ratings.
- New menus: a home screen in the colours of your club, both teams side by side with their captains in a studio, and hints for keyboard or controller, whichever was used last. The game remembers what you have changed about each club. The match can be watched behind the pause page, next to its figures.
- Colours that also people with colour blindness can tell apart, for the menus, the markers and the clubs' shirts, with a sign of its own for each team. All text stands out from what is behind it by at least 4.5 to 1.
- New scoreboard and radar, and settings with three levels of picture quality, full screen, vertical sync and a frame rate display.

### Engineering
- The game closes every time. It used to hang now and then, because the engine waited for work that nobody did any more.
- One pipeline tests the simulation and builds the game side by side, on current tools, and a release publishes that build without making it again.
- Tests are grouped by subject. Every asset can be rebuilt from its sources with one script each.
