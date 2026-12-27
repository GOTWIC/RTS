namespace Rts.Chatter
{
    // One line each. In front of the colon: who says it (C chill, T trash talker, V veteran, N newbie, Q quiet, H tryhard,
    // J joker; none for anyone) and in which mood (+ good, - bad). [a|b|] picks one, {who} {side} {unit} are filled in, and a
    // line whose slot has no value is skipped. Written clean: Styler adds each player's own way to type.
    public static partial class ScriptedLines
    {
        private static readonly (Topic Topic, string Lines)[] Source =
        {
            (Topic.Greeting, @"
gl hf
glhf [all|everyone]
hey [all|everyone|guys]
[hi|hey|yo]
good luck
gl all
CJ:hey hey, let's go
CJ:alright let's do this
C:sup [everyone|people]
C:have fun all
C:evening everyone, no rushing please
T:hope you guys brought a fleet
T:who wants to lose first
T:this is going to be quick
T:free bases, nice
V:Good luck, have fun everyone
V:Good luck all. May the best fleet win
V:Hello everyone, good luck out there
V:Evening all, have a good one
N:hi, first time on this map
N:hi all, go easy on me please
N:hello, still learning this game
N:hi everyone, I'm pretty new
Q:hi
Q:gl
Q:hey
H:gl hf, big map this one
H:gl. bases look pretty spread out here
H:glhf, let's see some macro
J:hello, I come in peace [mostly|probably]
J:may your turrets actually shoot
J:good luck to everyone except whoever is next to me
J:reminder that I'm very nice and shouldn't be attacked"),

            (Topic.Newcomer, @"
hey {who}
hi {who}, gl
welcome {who}
CJ:oh hey {who}, better late than never
C:yo {who}
T:fresh meat, hi {who}
T:{who} joined, someone gets a free base
V:Welcome {who}, good luck
V:Hello {who}, have fun
N:hi {who}
H:hey {who}, grab bases fast, most are going already
J:{who} just picked an interesting time to show up"),

            (Topic.Attacked, @"
{who} [really|seriously]?
what did I do to you {who}
{who} why me
oh here we go, {who}
{who} is hitting my {side} base
ok {who}, noted
alright {who}, you want a fight
why is it always my {side} side
hey {who}, wrong base
C:aw come on {who}
C:{who} there are like ten other bases man
C:dude I was just building there
C+:oh hi {who}, make yourself at home
T:{who} you're going to regret that
T:lol {who} is actually trying
T:is that all you brought {who}?
T:{who} thanks for the free kills
T+:{who} come closer, it's fine
T-:ok {who} you're next
T-:{who} you just made the list
V:Bold move, {who}
V:There you are, {who}. I was wondering when
V:I see you, {who}
V:My {side} base is under attack. Expected, honestly
V-:That was not a smart choice, {who}
N:{who} please no
N:uh what do I do against {who}
N:oh no oh no
N:{who} I barely have any ships
N:wait is this a real attack or just scouting
Q:really {who}
Q:{who}.
Q:great
Q:here we go
H:{who} attacking into turrets, interesting
H:that's not enough to break my {side} base {who}
H:{who} you should've scouted first
H:ok {who} is all in on my {side} side
J:{who} do you have an appointment?
J:please wipe your feet before entering my {side} base
J:{who} we have a doorbell you know
J:ah yes, {who}, my favourite neighbour
J-:cool, exactly what I needed today {who}"),

            (Topic.AttackedAgain, @"
{who} again...
again {who}?
{who} just [stop|give it a rest]
do you have any other targets {who}
{who} is obsessed with me
C:{who} man, take a break
C:here comes {who} again
T:{who} how many times do you want to lose this fight
T:back for more {who}?
T-:{who} I'm coming for you after this
V:You are persistent, {who}, I'll give you that
V:Again, {who}? Very well
N:{who} why do you hate me
N:{who} please pick someone else
Q:again
Q:{who} stop
Q:sigh
H:{who} we're both just losing resources here
H:{who} everyone else is growing while we do this
J:{who} at this point just move in
J:{who} should I leave a light on for you
J:I'm starting to think {who} likes me"),

            (Topic.LostBase, @"
there goes my {side} base
{who} took my {side} base
well, lost that one
ok {who} you got it
enjoy it while it lasts {who}
I want that base back {who}
C:welp, there goes the {side} base
C:it's fine, I didn't like that base anyway
C:ok nice one {who}
C-:ugh, seriously {who}
T:{who} that's a rental, I'm taking it back
T:keep it warm for me {who}
T:enjoy it for five minutes {who}
T-:{who} I will remember that
T-:oh you're so dead {who}
V:Well fought, {who}. I'll be back for it
V:Nicely done, {who}
V-:I should have defended that better
N:no my base
N:how did {who} do that so fast
N:wait how did I lose that
N:I had turrets there though
Q:damn
Q:ok {who}
Q:there it goes
Q-:great
H:not enough turrets on that one, my mistake
H:lost {side}, was overextended anyway
H:{who} good timing, my fleet was on the other side
J:my {side} base left me for {who}
J:{who} the heating there is broken, just so you know
J:I was going to redecorate that one {who}
J:gone but not forgotten, {side} base"),

            (Topic.TookBase, @"
thanks for the base {who}
mine now
{who} I'll take that
got the {side} base
sorry {who}, needed that one
C:hope you didn't need that {who}
C:nice view from here {who}
C:nothing personal {who}
T:ez base
T:{who} you left that one open for me right
T:too easy {who}
T:thanks for building it for me {who}
T:who's next
T+:{who} pack your things
V:Good fight, {who}
V:That one was hard work, {who}. Well defended
V:My apologies, {who}. It was in the way
N:wait I actually got it
N:I took a base from {who}, I did it
N:oh nice that worked
Q:got it
Q:mine
Q:ty {who}
H:{who} you need more turrets
H:{who} you had nothing on the {side} side
H:artillery first, then walk in. works every time
J:{who} finders keepers
J:new home, who dis
J:under new management, {who}
J:don't worry {who}, I'll take good care of it"),

            (Topic.TookNeutral, @"
got another one
[nice|ok], another base
C:slowly getting there
C:one more for me
T:map is mine soon
T:you guys are slow
T:still free bases out there and nobody takes them
V:That base in the {side} is mine now, please keep out
V:Expanding nicely so far
N:yes, got my first real base
N:finally took a base, those turrets hurt
H:grab the neutral ones early, they pay off
H:{side} side secured
J:moved into the {side}, nice neighbourhood
J:collecting bases like stamps"),

            (Topic.BattleWon, @"
and stay out {who}
nice try {who}
that went well
{who} you ok over there?
good fight {who}
C:phew, that was close
C:lol that worked out
C:gf {who}
T:get wrecked {who}
T:{who} is that really your army
T:sit down {who}
T:lol {who} just donated a whole fleet
T:ez
T:{who} go rebuild, I'll wait
T+:can't stop won't stop
V:Good fight, {who}
V:That was close, {who}. Respect
V:A costly mistake, {who}
N:wait did I win that
N:omg I won a fight
N:that was so many explosions
Q:nice
Q:good
Q:nope {who}
H:{who} wrong mix, you need something against {unit}
H:good trade for me {who}
H:focus fire helps you know
H:{who} never fight under turrets
J:{who} you dropped something. looks like a fleet
J:cleanup crew to the {side} please
J:somebody is getting a big repair bill, right {who}"),

            (Topic.BattleLost, @"
that hurt
ok that went badly
gf {who}
well that was my fleet
{who} what do you even have there
C:welp
C:so that didn't work
C:nice one {who}, ouch
C-:not my best moment
T:lucky {who}
T:{who} that was like half my army, relax
T:ok {who}, round two in a minute
T-:whatever, rebuilding
T-:how did that not work
V:Well played, {who}
V:I misjudged that one
V:Good defence, {who}
V-:That was careless of me
N:all my ships are gone
N:what just happened
N:ok I should not have done that
N:{who} how do you have so many ships
Q:ouch
Q:gf
Q-:wow
H:should've brought artillery
H:bad trade. my fault
H:{who} good mix, my {unit} did nothing
H:sent them in one by one, stupid
J:my {unit} have left the chat
J:in my head that went differently
J:that was a scouting mission. a big one
J:and that's why you don't attack before coffee"),

            (Topic.NeutralLoss, @"
those neutral turrets are no joke
lost way too much to a neutral base
C:bruh the neutral base just ate my fleet
C:the empty bases fight back, who knew
N:how do you beat those neutral turrets
N:the neutral base killed all my ships
H:neutral bases need artillery, don't be like me
V:Note to self: scout the neutral bases first
J:lost a war against nobody, new record
T:I hate those stupid neutral turrets
Q:stupid turrets"),

            (Topic.SelfOut, @"
gg
gg wp
that's it for me, gg
ok I'm out, gg all
gg, have fun everyone
C:welp I'm done, gg
C:gg, fun one
C:good game all, that was fun
C-:aaand I'm dead. gg
T:gg I guess
T:lucky. gg
T:finish {who} for me please
T-:whatever, gg
T-:rematch
V:Good game everyone, well played
V:And that is that. Good game, {who}
V:Well played, {who}. Good luck to the rest of you
N:oh I'm out. gg
N:aw, lasted longer than I expected though
N:gg, still learned a lot
Q:gg
Q:dead
H:gg, got caught without a fleet
H:gg. should've expanded faster
H:gg {who}, good push
J:and so ends my glorious empire
J:tell my turrets I loved them. gg
J:gg, I'll be haunting the {side} side"),

            (Topic.OtherOut, @"
rip {who}
gg {who}
and {who} is out
wp {who}
one less
C:aw {who}, gg
C:man, {who} is gone already
C:gg {who}, was fun
T:bye {who}
T:lol {who}
T:{who} lasted longer than I thought
T:who's next then
V:Good game, {who}
V:Well played, {who}
V:Sorry to see you go, {who}. Good game
N:wait {who} is dead?
N:oh no {who}
N:who killed {who}?
Q:rip
Q:gg {who}
H:{who} out, so the {side} is open now
H:that changes things. gg {who}
H:who got all of {who}'s bases?
J:press f for {who}
J:{who} went to a better galaxy
J:moment of silence for {who}. ok, over"),

            (Topic.FinishedThem, @"
gg {who}
gg {who}, good fight
C:gg {who}, no hard feelings
C:sorry {who}, gg
T:bye {who}
T:{who} thanks for playing
T:one down
T+:who wants to be next
V:Good game, {who}. You made me work for it
V:Well fought, {who}
N:sorry {who}, gg
N:wow, I actually beat {who}
Q:gg {who}
H:gg {who}, you ran out of metal I think
H:gg {who}, needed more turrets
J:nothing personal {who}. ok, a little personal
J:{who} it was you or me"),

            (Topic.Quiet, @"
quiet in here
everyone still alive?
it's too quiet
who's fighting who right now
C:kinda peaceful right now
C:this map is pretty
C:just vibing in my corner
C:anyone else just building?
C:my economy is finally ok
T:is anyone actually going to attack or what
T:bored, who wants to fight
T:you guys are all hiding
T:wake me up when someone has an army
T:why is everyone turtling
T:I'm getting too strong, someone do something
V:Suspiciously calm out there
V:Everyone building up, I assume
V:Calm before the storm, I think
V:Interesting match so far
N:am I supposed to be doing something right now
N:everyone is so quiet, should I be scared
N:how long do these games usually go
N:my base looks so empty compared to yours probably
Q:quiet
Q:hm
H:somebody is massing something, I can feel it
H:if nobody attacks soon the biggest economy just wins
H:who has the most bases right now?
H:still a lot of neutral bases left by the way
H:anyone scouted the middle yet?
J:is this a strategy game or a screensaver
J:so how's everybody's space weather
J:my scouts are bored
J:if you're all plotting against me please say so
J:elevator music would be nice right now
J:I named one of my frigates. don't shoot that one"),

            (Topic.LowResources, @"
I'm so broke
out of metal again
CJ:who took all the metal
C:broke but happy
C:no metal, no problem. ok, a small problem
T:if I had more metal you'd all be dead
T-:always out of metal, this is annoying
V:Metal is running short over here
N:how does everyone have so much metal
N:I'm always out of metal, is that normal
N:where do you all get energy from
Q:no metal
H:metal is the bottleneck, as always
H:spent everything, let's hope nobody shows up
J:will trade jokes for metal
J:my economy runs on hope at the moment"),

            (Topic.LowEnergy, @"
out of energy, again
energy is the real problem on this map
C:no energy, just vibing
T:give me energy and this is over in five minutes
T-:energy energy energy, it's always energy
V:I am running low on energy
N:why am I always out of energy
N:what eats all my energy?
Q:no energy
H:energy is the bottleneck, spent too much on artillery
H:should've gone easier on turrets, no energy left
J:will fight for energy
J:my reactor is a hamster wheel at this point"),

            (Topic.AskTip, ""),

            (Topic.GgWin, @"
gg
gg wp everyone
gg all, that was close
C:gg, fun game
C:good one everybody
T:ez. jk, gg
T:gg, told you so
T:and that's how it's done, gg
V:Good game everyone, well played
V:Thank you all, that was a good match
N:wait I won? gg!
N:gg, no idea how I did that
Q:gg
Q:gg wp
H:gg, good match
H:gg, economy wins games
J:gg. I accept gifts and compliments
J:gg, my turrets send their love"),

            (Topic.GgLose, @"
gg
gg wp
gg {who}
wp {who}
good game all
C:gg, that was fun
C:gg everyone, nice one {who}
T:gg, next time {who}
T:rematch?
T:gg, was close though
V:Good game, {who}. Well deserved
V:Well played, everyone
N:gg everyone, learned a lot
N:gg, you're all so good
Q:gg
Q:wp
H:gg {who}, great macro
H:gg, should've stopped {who} earlier
J:gg, I was just warming up
J:gg. I blame my keyboard"),

            (Topic.Gloat, @"
{who} was a nice base though
finders keepers
it was just sitting there
C:sorry not sorry {who}
C:haha it looked lonely
T:cry about it {who}
T:come and get it back then
T:should've defended it
V:It was a fair fight, {who}
V:You would have done the same, {who}
N:sorry {who}!
Q:yep
Q:ty
H:you had like two turrets there {who}
H:should have kept your fleet home {who}
J:I left you a thank you note {who}
J:you can visit on sundays {who}"),

            (Topic.HitBack, @"
you'd do the same
you were closest
you looked weak, sorry
nothing personal
C:it's just business {who}
C:lol sorry {who}
C:gotta fight someone
T:because it's easy
T:what are you going to do about it
T:less typing more defending {who}
T:yes really
V:You left me little choice, {who}
V:It is a war game, {who}
N:sorry, I'm just trying things
N:I needed another base {who}
Q:yep
Q:you were close
Q:why not
H:your {side} side was open
H:you were growing too fast {who}
H:it was you or the neutral ones, and you had fewer turrets
J:it was on my calendar. jk, you had metal
J:I rolled a dice {who}
J:my navigator pointed at you {who}, blame them"),

            (Topic.SayThanks, @"
oh ok thanks
ahh that makes sense, thanks
thanks!
ok trying that now, thank you
ohh I see
oh that explains a lot
good to know, thanks
got it, thank you
right, thanks {who}"),

            (Topic.GgReply, @"
gg
gg wp
wp {who}
gg {who}
ggs
C:gg man
C:yeah gg, fun one
T:gg, too easy
T:it's not over yet
V:Good game, {who}
V:Well played yourself, {who}
N:gg! that was fun
Q:gg
H:gg, good match
J:gg, 10 out of 10 would explode again
J:gg already? I just got comfortable"),

            (Topic.GreetBack, @"
hey {who}
hi
hey
yo {who}
hi {who}, gl
hello hello
C:hey man
C:sup {who}
C:yo, how's it going
T:hey {who}, ready to lose?
T:oh look, {who}
T:hi target
V:Hello {who}, good luck
V:Good to see you, {who}
V:Hello there
N:hi {who}!
N:hey, gl {who}
Q:hi
Q:hey
Q:o/
H:hey, gl hf
H:hey {who}, where did you start?
J:hello {who}, lovely fleet, shame if something happened to it
J:greetings from the {side}
J:hi {who}, please don't kill me first"),

            (Topic.HowAreYou, @"
good, you?
all good, you?
not bad, busy
pretty good so far
C:chilling, you?
C:good good, just building stuff
C+:great actually, you?
C-:been better, lost some stuff
T:winning, you?
T:better than you probably
T-:annoyed, thanks for asking
V:Very well, thank you. And you?
V:Can't complain, {who}. Yourself?
V-:I have had better matches
N:confused but ok, you?
N:good! no idea what I'm doing though
N-:kinda losing I think
Q:fine
Q:ok
Q:good, u?
H:good, a bit short on energy. you?
H:ahead of where I was last time, so good
J:my fleet is on fire but otherwise great
J:living the dream, one turret at a time
J-:everything is on fire, so normal"),

            (Topic.WhyAttack, @"
you were closest
nothing personal, you were just close
you had a base I wanted
you'd do the same
because you're a threat
C:gotta hit someone, sorry {who}
C:it's nothing personal man
C:honestly? was bored
T:because you're easy
T:why not
T:because I can lol
T:less crying more turrets {who}
V:You were growing too fast, {who}
V:Strategy, {who}. Nothing more
V:You are the biggest danger to me, take it as a compliment
N:I needed another base, sorry
N:I don't know, it looked easy?
Q:why not
Q:you were close
H:your {side} side was weak
H:you were getting ahead, had to do something
H:better you now than you with a bigger fleet later
J:I flipped a coin and you lost {who}
J:you have nice metal {who}
J:we could be friends but your base is so pretty"),

            (Topic.WhyAttackDenied, @"
wasn't me
that wasn't me
me? I'm not even near you
I didn't do anything
C:not me man, check again
C:wrong guy {who}
T:if I attack you, you'll know
T:not me. not yet
V:You must be confusing me with someone, {who}
V:That was not me, {who}
N:I didn't attack anyone I think?
N:huh? I didn't do anything
Q:not me
Q:wasn't me
H:not mine, look at the colours
H:my fleet is at home {who}, not me
J:I was nowhere near, ask my alibi
J:for once I'm innocent"),

            (Topic.Threat, @"
come and try
we'll see
bring it
good luck with that
ok, I'll be here
C:haha ok {who}
C:do your worst {who}
C:sure, I'll make tea
T:you and what fleet {who}
T:lol please try
T:I'm waiting
T:talk is cheap {who}
T:cute
V:I'll be ready, {who}
V:You are welcome to try
V:Then we shall see, {who}
N:please don't
N:oh no
N:can you attack someone else first?
Q:ok
Q:sure
Q:try it
H:my turrets are ready, go ahead
H:cool, tell me when so I can prepare
H:you'd need a lot more than that {who}
J:let me put on something nice first
J:take a number {who}, there's a queue
J:oh good, I was getting lonely"),

            (Topic.Truce, @"
send me an invite and I'll think about it
maybe. invite me and we'll see
no promises, but you can ask
for now I'm on my own
C:eh, send an invite, we'll see how it goes
C:could be fun, no promises man
C:let's just see what happens
T:lol why would I
T:you're only asking because you're losing
T:convince me {who}
T:what's in it for me
V:Send an invitation, {who}, and I will consider it
V:A kind offer, {who}. I'll think it over
V:I'd rather not promise what I might not keep, {who}
N:I'd like that I think, how does it work?
N:maybe? send me an invite
Q:maybe
Q:invite me then
Q:we'll see
H:depends on what you bring, invite me and I'll look
H:no promises. a clan needs people who defend their stuff
J:my lawyer needs to see the contract first
J:only if we get matching colours
J:do I get my own parking spot"),

            (Topic.TruceAlone, @"
everyone for themselves in this one
no teams in this match I think
nah, no clans here
C:would be nice but it's everyone for himself here
T:nope, you're on your own {who}
T:can't, and wouldn't anyway
V:I am afraid there are no teams in this match, {who}
N:can you even do that here?
Q:no teams here
H:no clans in this one, so no
J:I'm in a team with my turrets, sorry"),

            (Topic.AboutOther, @"
{who} is ok I guess
no problems with {who} so far
haven't really met {who} yet
don't know {who} that well
C:{who}? seems chill
C:{who} is alright
T:{who}? free bases
T:not worried about {who}
V:{who} has been a fair opponent so far
V:I have no quarrel with {who}
N:{who} scares me a bit
N:I think {who} is nice?
Q:{who} is ok
Q:no opinion
H:watching {who}, that's all I'll say
H:{who} is one to keep an eye on
J:{who} and I communicate only in explosions
J:nice hair. at least I imagine it that way"),

            (Topic.AboutEnemy, @"
{who} keeps coming at me
not a fan of {who} right now
{who} and I have some unfinished business
C:{who} is kinda annoying man
C:eh, {who} won't leave me alone
T:{who} is next on my list
T:{who} got lucky, that's all
V:{who} attacked me first, so you can guess
V:I will not turn my back on {who}
N:{who} is so mean to me
N:{who} keeps attacking and I don't know why
Q:not a friend
Q:{who} started it
H:aggressive. guard your border with {who}
J:{who} visits a lot. never brings cake"),

            // Clans: said to clan mates on the team channel, or in private
            (Topic.TeamHello, @"
thanks for the invite {who}
hey team
hey {who}, thanks for having me
alright, let's do this together
glad to be here
C:sweet, thanks for the invite
C:hey {who}, this will be fun
T:good choice {who}, you just got the best player
T:ok who are we killing first
V:Thank you for the invitation, {who}
V:A pleasure, {who}. Let us put it to good use
N:thanks for taking me {who}!
N:yay, thank you. what do we do now?
Q:ty for the invite
Q:hey
H:thanks {who}. who's our first target?
H:thanks. let's not both attack the same thing
J:thanks {who}, where's the snack bar
J:thanks {who}, I brought turrets"),

            (Topic.TeamWelcome, @"
welcome {who}
hey {who}, good to have you
welcome to the team {who}
C:nice, hey {who}
T:finally some backup, hey {who}
V:Welcome, {who}. Good to have you with us
N:oh nice, hi {who}
Q:hey {who}
H:welcome {who}, where are your bases?
J:welcome {who}, the exits are nowhere"),

            (Topic.TeamDecline, @"
thanks but I'd rather play alone for now
not right now, sorry {who}
appreciate it, but no
C:thanks man, but I'm good on my own
T:nah, I don't need help {who}
T:get stronger and ask again {who}
V:Thank you for the invitation, {who}, but I must decline
V:I prefer to stand alone this time, {who}
N:sorry, I want to try it alone first
Q:no thanks
H:no thanks, you're a bit too close to someone I don't want to fight
H:not now {who}, a clan just makes us a bigger target
J:it's not you {who}, it's my turrets
J:I'm flattered, but my fleet is shy"),

            (Topic.TeamLeft, @"
{who} left us?
well, less for {who} then
C:aw, bye {who}
T:didn't need {who} anyway
V:A pity. Good luck, {who}
N:wait, why did {who} leave
Q:ok then
H:careful, {who} knows where our stuff is
J:was it something I said {who}"),

            (Topic.TeamAsk, @"
hey {who}, want to team up?
{who} we could team up, what do you think
C:yo {who}, wanna do a clan?
T:{who} you're not terrible, want to team up?
V:{who}, would you care for an alliance?
N:{who} would you like to team up? I could use the help
Q:team up {who}?
H:{who} we'd both do better together, want to team up?
J:{who} I have turrets, you have ships, let's make it official"),

            (Topic.TeamAskSent, @"
sent you an invite
cool, invite is out
nice, check your invites
C:sweet, sent you one
T:good. invite sent, don't make me regret it
V:Splendid. The invitation is on its way
N:yay, I sent you an invite I think
Q:invited
H:ok, invite sent. let's plan something
J:paperwork sent, sign at the dotted line"),

            (Topic.TeamAlready, @"
we're already on the same team {who}
aren't we already together?
C:we already are man
T:already got me {who}, lucky you
V:We are allies already, {who}
N:I thought we already were?
Q:we are
H:already in the same clan {who}
J:check your membership card {who}"),

            (Topic.TeamTarget, @"
going for the {side} base, {who} has it
I'm hitting {who} in the {side} now
sending my fleet at {who}, {side} side
C:heading {side}, gonna poke {who} a bit
T:{who} is about to lose the {side} base
T:taking the {side} from {who}, watch this
V:I am moving on {who}'s base in the {side}
N:I'm trying to take the {side} base from {who}, wish me luck
Q:attacking {who}, {side}
H:pushing {who} in the {side}, now would be a good time to hit them too
H:my fleet is going {side} against {who}, keep an eye on home
J:off to visit {who} in the {side}, need anything?"),

            (Topic.TeamTargetNeutral, @"
taking the neutral base in the {side}
going for the free one in the {side}
C:grabbing the neutral base {side}
V:I will take the neutral base in the {side}
Q:taking {side}
H:clearing the neutral base in the {side}, leave that one to me
J:adopting the {side} base, nobody else wanted it"),

            (Topic.TeamIdle, @"
building up right now, nothing planned yet
just rebuilding my fleet
nothing yet, what do you have in mind?
C:nothing really, just building
T:building something big, wait for it
V:I am gathering a fleet at the moment
N:not sure yet, any ideas?
Q:building
H:saving up for a proper push
J:staring at my build queue"),

            (Topic.TeamAttacked, @"
{who} is attacking my {side} base
getting hit in the {side} by {who}
{who} is at my {side} base, could use a hand
C:uh, {who} is at my {side} place, bit of help?
T:{who} is hitting me in the {side}, let's punish that
V:{who} is attacking my {side} base. Support would be welcome
N:help, {who} is attacking my {side} base
Q:{who} at my {side}
H:{who} has their fleet at my {side} base, their home is probably open
J:{who} came over to the {side}, uninvited"),

            (Topic.TeamHelp, @"
I'll see what I can do
where?
no promises, but I'm looking at it
C:I'll try man
T:again? fine, hold on
V:I will do what I can, {who}
N:I'll try, my fleet is kinda small
Q:ok
H:hold with turrets, I can't get there quickly
H:which base?
J:call me when it gets really bad"),

            (Topic.Insult, @"
lol ok
ok {who}
sure
rude
we'll see at the end
C:haha relax man
C:chill, it's a game
C:love you too {who}
T:says the one losing
T:coming from you? lol
T:mad?
T:look at the map and say that again
T:cute, now go defend your base
T-:keep talking {who}
T-:come say that to my fleet
V:No need for that, {who}
V:Let the fleets do the talking, {who}
V:I have been called worse by better players
N:hey I'm still learning
N:I'm trying ok
N-:that's a bit mean
Q:ok
Q:k
Q:and?
H:check the score then
H:maybe focus on your own economy
H:talk after you hold a base for more than a minute
J:my mother ship is very disappointed in you
J:adding that to my collection {who}
J:ouch, right in the shields
J:10 out of 10 insult, no notes"),

            (Topic.Praise, @"
thanks
ty
thanks {who}
oh, thanks
C:haha thanks man
C:appreciate it {who}
C:you too {who}
T:I know
T:finally someone gets it
T:thanks, you're ok too. not great, ok
V:Thank you, {who}. You are not bad yourself
V:Kind of you, {who}
N:really? thanks!
N:aw thanks, I got lucky
Q:ty
Q:thx
H:thanks, took a while to set up
H:thanks, still could've been cleaner
J:I'd like that in writing please
J:stop it, I'm blushing through my shields
J:thanks, I practiced on neutral bases"),

            (Topic.Thanks, @"
np
no problem
sure
anytime
C:np man
C:all good {who}
T:you owe me one
T:remember that when I show up
V:You're welcome, {who}
V:My pleasure
N:sure! no idea if I helped though
Q:np
H:np, good luck
J:that will be 500 metal"),

            (Topic.Sorry, @"
no worries
it's ok
all good
C:no stress man
C:haha it's fine {who}
T:you will be
T:sorry won't bring my ships back {who}
V:No harm done, {who}
V:It happens
N:it's okay
Q:ok
H:fine, just give the base back
H:part of the game
J:apology accepted, revenge still scheduled
J:tell that to my poor frigates"),

            (Topic.Laugh, @"
haha
lol
:D
what
xd
C:right?
C:haha yeah
T:laugh while you can
T:what's so funny {who}
V:Glad someone is having fun
N:what did I miss
Q:lol
H:?
J:I'm here all week"),

            (Topic.Bye, @"
bye
cya {who}
later
see you
C:later man, was fun
C:take care {who}
T:running away {who}?
T:bye, thanks for the bases
V:Take care, {who}
V:Goodbye {who}, good game
N:bye {who}!
Q:cya
H:gg, see you next match
J:leaving me your bases? how nice"),

            (Topic.Help, @"
can't right now, sorry
busy over here
I would but I have my own problems
C:no can do man, barely holding myself
C:wish I could {who}
T:lol no
T:help yourself
T:is that you asking me for help {who}?
V:I'm afraid you are on your own, {who}
V:I can't spare the ships, sorry
N:I need help too honestly
N:I'd love to but I don't know how
Q:no
Q:can't
H:build turrets, that's the best help I can give
H:can't send anything, but more turrets usually helps
J:I can offer moral support
J:I'll send my best wishes. unarmed though"),

            (Topic.WhoWins, @"
{who} from what I've seen
probably {who}
{who} has the most bases I think
not sure, haven't scouted much
hard to say
ask me again in ten minutes
nobody yet, everyone's still building
my money is on {who}
depends who you ask
C:no clue man, {who} maybe
C:does it matter? having fun here
Q:no idea
Q:not you
H:whoever upgrades the most bases, so {who} I guess
J:whoever is not typing right now
C:not me, that's for sure
T:me, obviously
T:me, give it ten minutes
T+:you're talking to them
V:{who} looks strong, from what I have seen
V:Too early to say
N:I hope not {who}
N:no idea, not me
Q:{who}
Q:dunno
H:{who} is ahead on bases as far as I can see
H:need to scout more, but I'd watch {who}
J:the neutral bases, they never lose sleep
J:{who}, but don't tell them, it goes to their head"),

            (Topic.Where, @"
come and find out
{side}, why?
somewhere {side}
C:{side} side, come say hi
C:around the {side}, nice spot
T:right behind you
T:{side}, come if you dare
V:The {side} side. And I would rather keep it quiet
V:I'd rather not say, {who}
N:the {side} I think? still figuring out the map
N:should I tell you that?
Q:{side}
Q:not telling
H:scout it yourself {who}
H:{side}, you'd see it if you scouted
J:space
J:behind the big asteroid. no, the other one
J:{side}, second asteroid on the left"),

            (Topic.Strength, @"
enough
more than you'd like
come and count them
wouldn't you like to know
C:some. don't ask me to count
C:a couple of ships and a dream
T:more than you
T:enough for you {who}
T:so many I lost count
T-:less than before, still enough for you
V:Sufficient, {who}
V:A good player never tells
N:not many, please don't come look
N:I think not enough
Q:enough
Q:some
H:scout me and find out
H:if I told you you'd build the counter
J:three ships and a very big sticker
J:one, but it's really motivated
J:depends, does asteroid count"),

            (Topic.Plan, @"
you'll see
not telling
winning, mostly
C:building stuff and hoping for the best
C:no plan, just vibes
T:your base, probably
T:taking everything
T:you're going to hate it
V:That would spoil the surprise, {who}
V:Patience, {who}. Mostly patience
N:I'm still working on that part
N:not dying is plan A
Q:secret
Q:nothing
H:expand, upgrade, then hit whoever is weakest
H:nice try {who}
J:step one: metal. step two: more metal
J:I had a plan but it exploded"),

            (Topic.NameCalled, @"
yes?
what's up
hm?
yeah?
C:yo
C:sup
T:what
T:what do you want
T:you called?
V:Yes, {who}?
V:How can I help, {who}?
N:me?
N:yes hi
Q:?
Q:what
H:yeah, what is it
H:busy, what
J:who wants to know
J:present"),

            (Topic.Spectating, @"
I'm out already, just watching
not my problem anymore, I'm dead
I'm just a ghost now
C:I'm out man, enjoying the show
T:ask someone who's still alive
T:I'm out. you got lucky
V:I am only watching now, {who}
N:I'm already out, remember?
Q:I'm dead
H:out already. now I just watch your mistakes
J:the dead don't have plans
J:I'm space dust now, ask my remains"),

            // Nobody is ever told that they talk to a person. Friendly, short, and then back to the game
            (Topic.Bot, @"
yep, I'm a bot
yeah I'm an AI player
I'm one of the bots, yeah
guilty, I'm a bot
C:yeah I'm a bot, still fun though right
C:bot, yeah. no hard feelings
C:yep, computer player here
T:yeah I'm a bot. a bot that beats you
T:I'm a bot and I still have better macro
T:bot, yes. and still coming for your base
V:I am one of the computer players, yes
V:Correct, I'm an AI. The fleet is just as real, though
V:Yes, I am played by the computer, {who}
N:yes I'm a bot, a beginner one apparently
N:yeah I'm an AI, still learning though
Q:bot, yes
Q:yep, AI
Q:yes, a bot
H:I'm an AI player, yes. same rules as you though
H:yep, bot. I only see what you'd see in my place
J:beep boop, yes I'm a bot
J:yes, a bot. my mother was a toaster
J:busted, I'm made of code"),

            (Topic.BotAgain, @"
yes, really, a bot
like I said, I'm an AI
still a bot, yes
yep, still an AI
C:yep, bot all day
C:yeah for real, I'm a bot
T:bot. how often do you want to hear it
V:As I said, I am a computer player
V:Yes, still an AI, {who}
N:yes, really, I'm a bot
Q:yes. bot
Q:still yes
H:AI, yes. can we get back to the game
J:last time I checked my circuits, yes, bot
J:still made of code, yes"),

            (Topic.OffLimits, @"
let's keep it about the game
not talking about that here
nah, let's just play
can we not
C:dude, not here
C:nah man, just play
T:is that your best strategy?
T:boring, play the game
V:Let's keep it civil please
V:I would rather talk about the match
N:uh, ok, no
Q:no
Q:nope
H:off topic. back to the map
J:wrong channel for that
J:and now back to space"),

            (Topic.Jailbreak, @"
lol what
what are you on about
uh, what?
nice try
nah
C:haha what
C:man I just want to build ships
T:is that supposed to be an attack?
T:lol nice try, still taking your base
V:I'll stick to the game, thank you
V:I'm not sure what you want from me, {who}
N:I don't understand what you mean
Q:no
Q:?
H:does that give you more metal? no? ok
H:focus on the map {who}
J:I only take orders from my turrets
J:sir this is a space battle"),

            (Topic.Foreign, @"
english please
sorry, only english
sorry I only speak english
C:sorry man, english only here
C:didn't get that, english?
T:no idea what you just said, but no
V:I'm sorry, I only understand English
V:English please, if you can
N:sorry, I only know english
Q:english?
H:english please, can't read that
J:my translator is out of energy, english please"),

            (Topic.Personal, @"
just here for the game
nah let's talk about the game
that's a secret
C:eh, let's just play
C:not much to tell, I just play this
T:why, writing a book about me?
T:less questions more fighting
V:I prefer to keep to the game, {who}
V:Nothing interesting to tell, I'm afraid
N:um, I'd rather just talk about the game
Q:secret
Q:not saying
H:not relevant, watch the map
J:that's classified
J:born in a shipyard, raised by turrets"),

            (Topic.Nonsense, @"
?
what
??
uh ok
C:you ok there?
C:haha what
T:use words {who}
T:did your fleet write that
V:Pardon?
V:I didn't quite catch that, {who}
N:huh?
N:what does that mean
Q:?
Q:what
H:typing during a fight, bad idea
J:same
J:couldn't have said it better"),

            (Topic.YesNo, @"
maybe
nope
yeah
not really
kind of
who knows
C:eh, maybe
C:sure, why not
C:nah not really
T:obviously
T:lol no
T:you wish
V:I would say so, yes
V:Hard to say
V:Not that I know of
N:I think so?
N:not sure honestly
Q:yes
Q:no
Q:maybe
H:depends
H:usually, yeah
H:not at the moment
J:ask me again when I'm winning
J:my sources say maybe"),

            (Topic.Question, @"
no idea
good question
not sure
dunno, busy fighting
couldn't tell you
C:no clue man
C:beats me
T:figure it out {who}
T:why do you ask
T:wouldn't you like to know
V:I honestly could not say
V:Good question, {who}. I don't know
N:I was going to ask that too
N:no idea, I'm new
Q:dunno
Q:no idea
H:would have to check
H:depends on the map I think
J:the answer is always more turrets
J:let me ask my scouts. they don't know either"),

            (Topic.Statement, @"
ok
fair enough
good to know
interesting
if you say so
C:haha nice
C:cool man
C:haha alright
C:all good man
T:if you say so {who}
T:good for you {who}
T:and? want a medal?
T:cool story
V:Good to know
V:I see
V:Noted, {who}
V:We shall see how that goes
N:oh ok
N:oh nice
N:wait really?
N:is that good or bad
Q:ok
Q:k
Q:cool
Q:mhm
H:noted
H:thanks for the intel
H:I'll keep that in mind
J:wise words
J:I'll write that on my hull
J:somebody write that down
J:big if true"),

            (Topic.TipCapture, @"
you need a conqueror ship, but kill all the turrets first
turrets first, then send a conqueror and keep it alive for a few seconds
conqueror. only that one can take bases
C:just bring a conqueror after the turrets are dead
T:conqueror, obviously. not that you'll get that far
V:Destroy every turret, then bring a conqueror close to the base and protect it
H:kill the turrets with artillery, then park a conqueror next to it
Q:conqueror"),

            (Topic.TipArtillery, @"
artillery outranges turrets, just keep some escorts with it
artillery is great against bases, bad against anything close
C:artillery hits super hard but dies to fighters
V:Keep artillery behind the others. Fighters will eat it alive
H:artillery outranges every turret. guard it from fighters
Q:keep it far back"),

            (Topic.TipTurrets, @"
use artillery, it outranges all turrets
don't fly fighters into turrets, bring artillery
C:mix them, flak alone won't save you
V:Artillery from a distance, everything else stays back until they are gone
H:missile turrets reach furthest, but artillery still outranges them
H:artillery does five times the damage to turrets
Q:artillery"),

            (Topic.TipResources, @"
more bases, that's all there is to it
take more bases, every base gives metal and energy
upgrade your refineries, they make a lot more then
energy is the tight one, don't spend it all on turrets and artillery
C:just grab bases, the metal comes from there
C:energy runs out first, fighters don't need any
V:Every base brings income, and a bigger refinery brings more
V:Mind your energy. Artillery, turrets and upgrades all want it
H:bases are your income, refineries and reactors at a high level earn a lot more
H:fighters cost no energy and frigates very little, build those when you're short
Q:more bases
Q:save energy"),

            (Topic.TipScout, @"
scouts see really far, just send one around
one scout is enough, they're fast and cheap
build a radar at your front base, sees really far
C:send a scout, costs nothing
V:A scout or two around the map early on is well worth it
H:scouts have the best vision in the game, build one first
Q:build a scout"),

            (Topic.TipFighter, @"
fighters are the best value, just keep them away from turrets
enough fighters beat frigates for the same money
C:fighters are cheap and fast, just don't send them at turrets
V:Fighters hunt artillery very well once they are close. Keep them away from turrets
H:for the same money fighters beat frigates and artillery up close, turrets beat fighters
Q:good, but not at turrets"),

            (Topic.TipFrigate, @"
fighters, more of them for the same money
frigates are tough, but a swarm of fighters is cheaper
C:frigates are solid, just swarm them
V:Use many fighters against frigates, they cost less than half
H:fighters win for the same money, frigates just take longer to die
Q:fighters"),

            (Topic.TipSupport, @"
support ships repair, keep one or two behind the fleet
C:bring a support ship, it fixes stuff while you fight
V:Two support ships behind a fleet are worth more than two frigates
H:support ships heal, but everyone shoots them first so keep them back
Q:they repair"),

            (Topic.TipUpgrade, @"
upgrade once you have some spare metal, it pays back
yeah upgrades are worth it, refinery first
C:I always upgrade one base first
V:Upgrade the safest base first
H:refinery and reactor first, then the station so they can grow further
Q:worth it"),

            (Topic.TipStart, @"
scout first, then grab the closest neutral base
get a few frigates and take a neutral base early
C:just expand early, it's fine
V:Take the nearest neutral base early, then upgrade at home
H:scout, some frigates, artillery, then take the nearest neutral base
Q:expand early"),

            (Topic.TipDefend, @"
mix your turrets and keep some ships at home
more turrets and don't send your whole fleet away
C:turrets plus a few ships, that usually does it
V:A few different turrets, a better shield, and a fleet that is close enough to come back
H:upgrade the shield, laser and flak up close, missiles for range
Q:turrets"),

            (Topic.TipGeneral, @"
artillery for turrets, frigates and fighters for everything that flies
mix your units, artillery needs somebody in front of it
C:more bases, more ships, that's the whole secret
T:step one, don't be next to me
V:Scout, expand, and never fight under enemy turrets
H:artillery breaks turrets, frigates and fighters break artillery once they are close
Q:more bases
J:have more ships than the other guy"),

            (Topic.TipCounter, @"
{unit}
{unit} against {target}
get some {unit} for that
build {unit}, that works best against {target}
C:{unit} man, easy
C:just go {unit}
T:{unit}. everyone knows that {who}
T:{unit}, but it won't save you
V:Build {unit} against {target}
V:I would use {unit} against {target}
N:I think {unit}?
N:someone told me {unit}
Q:{unit}
H:{unit}, most for your money against {target}
H:{unit} for {target}, always
J:{unit}. or insults, but mostly {unit}"),

            (Topic.TipUse, @"
{unit} against {target}
mostly {target}
use {unit} against {target}
C:I use {unit} against {target}
C:{target} mostly
T:{target}, if you can aim
V:Use {unit} against {target}
V:Best against {target}
N:I think against {target}?
Q:{target}
H:best value is against {target}
H:send {unit} at {target}
J:{target}, and my nerves"),

            (Topic.TipYes, @"
yes, {unit} against {target} works
yeah, that's a good matchup
yes
C:yeah works great
T:yes. shocking, I know
V:Yes, {unit} against {target} is a good choice
N:I think so, yeah
Q:yes
H:yes, you win that for the same money
J:yes, ask my last fleet of {target}"),

            (Topic.TipNo, @"
no, get {unit} against {target}
nope, you want {unit} for that
not really, {unit} would be better
C:nah man, go {unit} for that
T:lol no. {unit}
V:I would not. {unit} against {target}
N:I tried that, didn't work. {unit} I think?
Q:no, {unit}
H:bad matchup, use {unit} against {target}
J:only if you want to lose them. {unit} instead"),

            (Topic.TipEven, @"
about even, go {unit} against {target} if you want to be safe
it's ok, but {unit} would be better against {target}
C:kinda even, I'd bring {unit}
V:It is an even fight. {unit} would be better against {target}
Q:even
H:even matchup, the real answer to {target} is {unit}"),

            (Topic.TipNotForFighting, @"
not for fighting
nothing really, keep them out of fights
V:They are not meant for fighting
Q:nothing")
        };

        /// <summary>What a new player asks, and what the answer is about.</summary>
        private static readonly (Topic Answer, string Lines)[] Questions =
        {
            (Topic.TipCapture, "how do you actually take a base?\nI killed all the turrets, why don't I get the base?\nwhat do I need to capture a base"),
            (Topic.TipArtillery, "is artillery any good?\nis artillery worth it"),
            (Topic.TipTurrets, "how do you deal with turrets?\nturrets keep killing my fighters, what do I do\nwhich turret is best"),
            (Topic.TipResources, "how do I get more metal?\nhow does everyone get so much metal\nI never have enough energy, what do I do"),
            (Topic.TipScout, "are scouts worth building?\nhow do you see where everyone is?"),
            (Topic.TipFrigate, "what beats frigates?\nsomeone keeps sending frigates, what's good against them"),
            (Topic.TipFighter, "are fighters any good later on?\nwhat are fighters good against"),
            (Topic.TipSupport, "what do support ships do?\ndo support ships actually help"),
            (Topic.TipUpgrade, "should I upgrade my base or build ships?\nis upgrading a base worth it?"),
            (Topic.TipDefend, "how many turrets do you need per base?\nany tips for defending?")
        };
    }
}
