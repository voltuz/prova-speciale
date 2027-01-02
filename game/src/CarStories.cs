namespace RallyGame;

/// <summary>
/// What the showroom tells about a car. Checked for 0.23.0 against Wikipedia (season results 1992 and 1998, list of the Stratos's wins, Delta HF,
/// Impreza WRC), Stellantis Heritage, Classic and Sports Car, evo ("The anatomy of a WRC car", about this very Impreza) and the FIA forms.
/// The 106 was added in 0.25.0 from supercars.net (1993 Peugeot 106 Rallye), juwra.com (Corsica 1994), Motor Sport (December 1994) and evo. The GTA was added in 0.29.0 from Bonhams
/// (sale of this very chassis, 2017), Wikipedia (Alfa Romeo GTA, after Maurizio Tabucchi), ewrc-results.com and FIA form 1557. Sources disagree on how many Stratos were built, so the number is left out. Figures of the game itself come from the car files.
/// The Xsara was added in 0.36.0 from Wikipedia (Citroen Xsara Kit Car, 1999 Rally Catalunya, 1999 Tour de Corse), juwra.com (results of Corsica 1999) and FIA form A-5583.
/// </summary>
public sealed record CarStory(string Line, string[] Story, (string year, string what, string who)[] Wins, string Tally, string Engine, string Drive, string Listen)
{
    public static CarStory Of(CarInfo car) => All[car.Id];
    static readonly Dictionary<string, CarStory> All = new()
    {
        ["stratos"] = new("Built for nothing but rallying",
            [
                "In 1970 Bertone showed the Strato's Zero in Turin: an orange wedge by Marcello Gandini, 84 cm high, entered through the windscreen. Cesare Fiorio, head of Lancia's rally team, saw a rally car in it.",
                "With the V6 of the Ferrari Dino behind its seats it became the first car designed from scratch for rallying. Nose and tail open in one piece, so that mechanics reach everything at once. Group 4 accepted it on 1 October 1974.",
                "Here it wears the Alitalia stripes that the works cars got in 1977.",
            ],
            [
                ("1974", "Sanremo, the first WRC win", "Munari, Mannucci"), ("1975", "Monte Carlo, then again in 1976 and 1977", "Sandro Munari"), ("74-76", "Makers' title, three times in a row", "Lancia"),
                ("1979", "Monte Carlo, entered privately", "Darniche, Mahé"), ("1981", "Tour de Corse, the last WRC win", "Darniche, Mahé"),
            ],
            "18 WRC wins from 1974 to 1981", "V6, 2.4 litres, across behind the seats", "rear wheels, plate-type locking differential",
            "Three double carburettors gulp air right behind your head. Lift off, and fuel spits out of both pipes in turn."),
        ["delta"] = new("Six titles in a row",
            [
                "The Delta HF came to the World Championship in 1987 and won the makers' title at once. It grew with every year: the Integrale, then 16 valves, and for 1992 the Evoluzione, called Deltona, the big Delta.",
                "Its body was stiffer, its arches wider, its wheels and brakes larger. Lancia had withdrawn officially at the end of 1991. The Jolly Club team ran the cars, still in the colours of Martini, and won the sixth title in a row. Nobody has repeated that.",
                "This is TO 76571S, start number 3, as Didier Auriol and Bernard Occelli drove it in the 1992 1000 Lakes.",
            ],
            [
                ("1992", "1000 Lakes in this livery, by 40 seconds", "Auriol, Occelli"), ("1992", "Six wins in one season, a record then", "Didier Auriol"), ("1992", "Portugal", "Juha Kankkunen"),
                ("1992", "Sanremo", "Andrea Aghini"), ("87-92", "Makers' title, six times in a row", "Lancia"),
            ],
            "46 WRC wins for all Delta HF", "4 cylinders, 2 litres, turbo, across the nose", "all four wheels, 47% to the front",
            "It breathes in below 3,000 rpm, then the turbo arrives all at once. Lift off at full boost and one big flame follows."),
        ["impreza"] = new("The boxer in blue",
            [
                "New rules for 1997, the World Rally Cars, allowed wider bodies. Prodrive took the two-door Impreza, and Peter Stevens, designer of the McLaren F1, shaped its arches in clay. It was made to look spectacular.",
                "This is one certain car, chassis R19 WRC. It started in Finland in 1997 with Kenneth Eriksson. Rebuilt for 1998, it won the Rally of Portugal with Colin McRae and Nicky Grist.",
                "After that it was raced privately for years. Its later owner had it restored to exactly how it won in Portugal, and that is how it stands here.",
            ],
            [
                ("1998", "Portugal in this very car, by 2.1 seconds", "McRae, Grist"), ("1998", "Tour de Corse", "McRae, Grist"), ("1998", "Acropolis", "McRae, Grist"),
                ("1998", "Third in the makers' championship", "Subaru"), ("95-97", "Makers' title, three times in a row", "Subaru"),
            ],
            "3 WRC wins in 1998", "4-cylinder boxer, 2 litres, turbo", "all four wheels, three active differentials",
            "A boxer throbs unevenly. Off the throttle the anti-lag keeps burning fuel in the exhaust, so that the turbo never sleeps."),
        ["106"] = new("Small, light and flat out",
            [
                "In 1993 Peugeot made a successor to the 205 Rallye for the class up to 1.3 litres: an engine of 1,294 cc that loves to rev, short gears, white steel wheels, red carpets, and little else. The FIA accepted it in January 1994.",
                "Group A allowed it a six-speed gearbox without synchronisers, larger brakes and a locking differential. What it can't do is win speed back that you gave away. Keep it rolling.",
                "This is the works car with start number 27, in which Fabien Doenlen and Hervé Sauvage won class A5 on the 1994 Tour de Corse. It has 118 hp here, like one that was driven privately. The works car is said to have had 130.",
            ],
            [
                ("1994", "Tour de Corse, first in class A5", "Doenlen, Sauvage"), ("1994", "Catalunya, sixth overall", "Azcona, Billmaier"), ("94-96", "Italian touring cars, class N7 each year", "106 Rallye drivers"),
                ("1997", "Florival, first in class N1 in his first rally", "Sébastien Loeb"),
            ],
            "13th overall in Corsica, with 1.3 litres", "4 cylinders, 1.3 litres, 8 valves, across the nose", "front wheels, plate-type locking differential",
            "The smallest engine here works the hardest. It wakes up above 5,000 rpm and sings to 8,300. Lift off, and it crackles."),
        ["gta"] = new("The little one that sings",
            [
                "GTA means Gran Turismo Alleggerita, the lightened one: Giugiaro's coupé for Bertone with a skin of aluminium. In 1968 came a small one for the class up to 1.3 litres. It weighs 760 kg, and each of its four cylinders has two spark plugs.",
                "Autodelta, the racing department of Alfa Romeo, sent chassis AR 775403 to the Tour de Corse in November 1969, Enrico Pinto and Jacques Santonacci at the wheel. They retired. One historian says it had two litres there. Here it has the 1.3 it raced with for years afterwards.",
                "The body is measured from that car and a red sister. It wears no number, only Alfa red with a white line, the cloverleaf of the racing cars since 1923 and the snake of the Visconti, once lords of Milan.",
            ],
            [
                ("1969", "Tour de Corse, its first event, retired", "Pinto, Santonacci"), ("1971", "6 Hours of the Nürburgring, first in class", "Larini, Viarreggio, Colzani"), ("1971", "Zandvoort Trophy, sixth overall", "Massimo Larini"),
                ("1972", "Brno, second overall", "Larini, Dini"), ("70-71", "European touring cars, makers' title twice", "Alfa Romeo"),
            ],
            "Second overall in Brno, with 1.3 litres", "4 cylinders, 1.3 litres, twin cams, eight plugs", "rear wheels, live axle, limited-slip differential",
            "Four open carburettor throats, one for each cylinder. Below 5,000 rpm it grumbles, above it howls, and it goes on howling to 9,000."),
        ["xsara"] = new("Two driven wheels against the world",
            [
                "Kit Cars were an idea of the nineties: take a small front-wheel drive car from the showroom, and the rules let you widen its body and free its engine. Citroën Sport began work in March 1997. Under Guy Fréquelin the sober Xsara became 16 cm wider.",
                "Without a turbo and without four-wheel drive, but with 280 hp at 8,750 rpm and only 960 kg, it was made for dry asphalt. In the French championship it won at its first start, in March 1998. A year later it beat every World Rally Car, twice in a row. The rules were changed soon after, and the Kit Cars became heavier.",
                "This is 22 BJM 92, start number 16, with which Philippe Bugalski and Jean-Paul Chiaroni won the Rally Catalunya in April 1999. Citroën still keeps it.",
            ],
            [
                ("1999", "Catalunya in this livery, the first WRC win", "Bugalski, Chiaroni"), ("1999", "Tour de Corse, by 34.7 seconds", "Bugalski, Chiaroni"), ("1999", "Tour de Corse, second", "Puras, Martí"),
                ("98-99", "French champion, twice", "Philippe Bugalski"), ("98-00", "Spanish champion, three times", "Jesús Puras"),
            ],
            "2 WRC wins in 1999", "4 cylinders, 2 litres, 16 valves, across the nose", "front wheels, plate-type locking differential",
            "No turbo muffles it. Each cylinder has a throttle of its own, and above 7,000 rpm they scream. Every pull at the lever cracks like a whip."),
    };
}
