using Bruktborsen.Api.Models;
using Bruktborsen.Api.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Bruktborsen.Api.Data;

// Testdata: brukte spill til Nintendo-konsoller.
// Coverbildene hentes fra libretro-thumbnails (bildesamlingen til RetroArch) på GitHub:
// https://github.com/libretro-thumbnails/libretro-thumbnails
// Filnavnene følger No-Intro/Redump-navnene i samlingen og må stemme tegn for tegn.
public static class DbSeeder
{
    public const string AdminRole = "Admin";
    public const string UserRole = "User";
    public const string DefaultPassword = "Passord1!";

    private const string BoxartBaseUrl = "https://raw.githubusercontent.com/libretro-thumbnails";

    // Hvilken mappe i libretro-thumbnails hver konsoll ligger i, og om spillet er kassett eller disk
    private sealed record Platform(string Repo, string Medium, string MediumDefinite);

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // Kjører migrasjoner automatisk ved oppstart
        await context.Database.MigrateAsync();

        // Roller og brukere
        foreach (var role in new[] { AdminRole, UserRole })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        await EnsureUserAsync(userManager, "admin@brukt.no", "Admin Adminsen", AdminRole);
        var ola  = await EnsureUserAsync(userManager, "ola@brukt.no",  "Ola Nordmann", UserRole);
        var kari = await EnsureUserAsync(userManager, "kari@brukt.no", "Kari Nordmann", UserRole);
        var per  = await EnsureUserAsync(userManager, "per@brukt.no",  "Per Pettersen", UserRole);

        // Er databasen allerede seedet, stopper vi her
        if (await context.Categories.AnyAsync()) return;

        // ---------- Kategorier: én per konsoll ----------
        var gb  = new Category { Name = "Game Boy" };
        var gc  = new Category { Name = "GameCube" };
        var ds  = new Category { Name = "Nintendo DS" };
        var ds3 = new Category { Name = "Nintendo 3DS" };
        var wii = new Category { Name = "Wii" };
        context.Categories.AddRange(gb, gc, ds, ds3, wii);

        var platforms = new Dictionary<Category, Platform>
        {
            [gb]  = new("Nintendo_-_Game_Boy",     "kassett", "kassetten"),
            [gc]  = new("Nintendo_-_GameCube",     "disk",    "disken"),
            [ds]  = new("Nintendo_-_Nintendo_DS",  "kassett", "kassetten"),
            [ds3] = new("Nintendo_-_Nintendo_3DS", "kassett", "kassetten"),
            [wii] = new("Nintendo_-_Wii",          "disk",    "disken")
        };

        var now = DateTime.UtcNow.Date;
        var listings = new List<Listing>();

        // ---------- Hjelpefunksjoner ----------
        // boxart = filnavnet i libretro-thumbnails uten ".png"
        // earlierPrices = tidligere priser før nåværende pris (gir PriceChange-rader)
        Listing Create(Category cat, ApplicationUser seller, string title, string boxart, int price, Condition cond,
                       int daysAgo, int[] earlierPrices, DateTime? endDate)
        {
            var platform = platforms[cat];
            var created = now.AddDays(-daysAgo);
            var listing = new Listing
            {
                Title = title,
                Description = Describe(title, cat.Name, platform, cond),
                Price = price,
                Condition = cond,
                Status = ListingStatus.Active,
                ImageUrl = BoxartUrl(platform.Repo, boxart),
                CreatedDate = created,
                Category = cat,
                SellerId = seller.Id
            };

            // Prisendringer fordeles jevnt mellom opprettelse og salg (eller i dag)
            var prices = earlierPrices.Append(price).ToArray();
            var step = ((endDate ?? now) - created).TotalDays / prices.Length;
            for (var i = 0; i < prices.Length - 1; i++)
            {
                listing.PriceChanges.Add(new PriceChange
                {
                    OldPrice = prices[i],
                    NewPrice = prices[i + 1],
                    ChangedDate = created.AddDays(step * (i + 1))
                });
            }

            listings.Add(listing);
            return listing;
        }

        Listing Active(Category cat, ApplicationUser seller, string title, string boxart, int price, Condition cond,
                       int daysAgo, params int[] earlierPrices) =>
            Create(cat, seller, title, boxart, price, cond, daysAgo, earlierPrices, null);

        Listing Removed(Category cat, ApplicationUser seller, string title, string boxart, int price, Condition cond, int daysAgo)
        {
            var listing = Create(cat, seller, title, boxart, price, cond, daysAgo, [], null);
            listing.Status = ListingStatus.Removed;
            return listing;
        }

        Listing Sold(Category cat, ApplicationUser seller, ApplicationUser buyer, string title, string boxart, int price,
                     int soldPrice, Condition cond, int daysAgo, int daysToSell, params int[] earlierPrices)
        {
            var soldDate = now.AddDays(-daysAgo + daysToSell);
            var listing = Create(cat, seller, title, boxart, price, cond, daysAgo, earlierPrices, soldDate);
            listing.Status = ListingStatus.Sold;
            listing.SoldDate = soldDate;
            listing.SoldPrice = soldPrice;
            listing.Offers.Add(new Offer
            {
                BuyerId = buyer.Id,
                Amount = soldPrice,
                Status = OfferStatus.Accepted,
                CreatedDate = soldDate.AddDays(-1)
            });
            return listing;
        }

        void Bid(Listing listing, ApplicationUser buyer, int amount, OfferStatus status, int daysAfterCreated = 1) =>
            listing.Offers.Add(new Offer
            {
                BuyerId = buyer.Id,
                Amount = amount,
                Status = status,
                CreatedDate = listing.CreatedDate.AddDays(daysAfterCreated)
            });

        // Prisene er satt slik at prisvurderingen viser alle utfall:
        // «Pokémon Red – sjelden!», HeartGold og Xenoblade blir «Høy», Galaxy 2 til 70 kr blir «Lav»,
        // og 3DS har bare 2 salg, så der vises «for lite data».

        // ---------- Game Boy (9 solgt, 5 til salgs) ----------
        var pokemonRed = Sold(gb, ola, kari, "Pokémon Red", "Pokemon - Red Version (USA, Europe) (SGB Enhanced)", 1200, 1100, Condition.LikeNew, 140, 6);
        Sold(gb, kari, per, "Pokémon Blue", "Pokemon - Blue Version (USA, Europe) (SGB Enhanced)", 450, 400, Condition.Used, 110, 4);
        Sold(gb, per, ola, "Tetris", "Tetris (World) (Rev 1)", 150, 120, Condition.Used, 210, 9);
        Sold(gb, ola, per, "Super Mario Land", "Super Mario Land (World)", 300, 280, Condition.Good, 70, 3);
        var linksAwakening = Sold(gb, kari, ola, "The Legend of Zelda: Link's Awakening", "Legend of Zelda, The - Link's Awakening (USA, Europe)", 850, 800, Condition.LikeNew, 160, 20, 1000);
        Sold(gb, per, kari, "Kirby's Dream Land", "Kirby's Dream Land (USA, Europe)", 180, 160, Condition.Used, 90, 5);
        Sold(gb, ola, kari, "Super Mario Land 2: 6 Golden Coins", "Super Mario Land 2 - 6 Golden Coins (USA, Europe)", 450, 420, Condition.Good, 45, 7);
        Sold(gb, kari, per, "Dr. Mario (etikett mangler)", "Dr. Mario (World)", 60, 50, Condition.Defect, 260, 15);
        Sold(gb, per, ola, "Metroid II: Return of Samus (forseglet)", "Metroid II - Return of Samus (World)", 2400, 2200, Condition.New, 35, 2);
        var pokemonRedHigh = Active(gb, per, "Pokémon Red – sjelden!", "Pokemon - Red Version (USA, Europe) (SGB Enhanced)", 3500, Condition.Used, 10);
        var pokemonYellow = Active(gb, ola, "Pokémon Yellow: Special Pikachu Edition", "Pokemon - Yellow Version - Special Pikachu Edition (USA, Europe) (CGB+SGB Enhanced)", 1400, Condition.LikeNew, 40, 1700, 1550);
        Active(gb, kari, "Wario Land: Super Mario Land 3", "Wario Land - Super Mario Land 3 (World)", 250, Condition.Used, 15);
        Active(gb, per, "Donkey Kong Land", "Donkey Kong Land (USA, Europe) (SGB Enhanced)", 350, Condition.Good, 25);
        var kirbySealed = Active(gb, ola, "Kirby's Dream Land (forseglet)", "Kirby's Dream Land (USA, Europe)", 1500, Condition.New, 5);
        Removed(gb, kari, "Metroid II: Return of Samus", "Metroid II - Return of Samus (World)", 350, Condition.Used, 70);

        // ---------- GameCube (7 solgt, 5 til salgs) ----------
        var melee = Sold(gc, kari, per, "Super Smash Bros. Melee", "Super Smash Bros. Melee (Europe)", 900, 850, Condition.LikeNew, 95, 4);
        Sold(gc, per, ola, "Mario Kart: Double Dash!!", "Mario Kart - Double Dash!! (Europe) (En,Fr,De,Es,It)", 600, 550, Condition.Good, 200, 10);
        var windWaker = Sold(gc, ola, per, "The Legend of Zelda: The Wind Waker", "Legend of Zelda, The - The Wind Waker (Europe) (En,Fr,De,Es,It)", 750, 700, Condition.LikeNew, 150, 21, 850);
        Sold(gc, kari, ola, "Metroid Prime", "Metroid Prime (Europe)", 250, 220, Condition.Used, 60, 3);
        Sold(gc, per, kari, "Super Mario Sunshine", "Super Mario Sunshine (Europe)", 450, 400, Condition.Good, 80, 5);
        Sold(gc, ola, kari, "Luigi's Mansion", "Luigi's Mansion (Europe)", 350, 300, Condition.Used, 120, 8);
        Sold(gc, kari, per, "Paper Mario: The Thousand-Year Door", "Paper Mario - The Thousand-Year Door (Europe) (En,Fr,De,Es,It)", 1500, 1400, Condition.LikeNew, 30, 2);
        var pikmin = Active(gc, ola, "Pikmin", "Pikmin (Europe) (En,Fr,De,Es,It)", 500, Condition.Good, 14);
        var animalCrossingGc = Active(gc, kari, "Animal Crossing", "Animal Crossing (Europe)", 1100, Condition.LikeNew, 35, 1300);
        Active(gc, per, "F-Zero GX", "F-Zero GX (Europe)", 300, Condition.Used, 11);
        var colosseum = Active(gc, ola, "Pokémon Colosseum", "Pokemon Colosseum (Europe)", 1000, Condition.LikeNew, 22);
        Active(gc, kari, "The Legend of Zelda: Twilight Princess", "Legend of Zelda, The - Twilight Princess (Europe) (En,Fr,De,Es,It)", 900, Condition.Good, 6);
        Removed(gc, per, "Luigi's Mansion", "Luigi's Mansion (Europe)", 400, Condition.Good, 90);

        // ---------- Nintendo DS (8 solgt, 5 til salgs) ----------
        var nsmb = Sold(ds, ola, kari, "New Super Mario Bros.", "New Super Mario Bros. (Europe) (En,Fr,De,Es,It)", 250, 220, Condition.Good, 100, 7);
        Sold(ds, kari, per, "Mario Kart DS", "Mario Kart DS (Europe) (En,Fr,De,Es,It)", 150, 130, Condition.Used, 130, 4);
        Sold(ds, per, ola, "Pokémon Diamond", "Pokemon - Diamond Version (Europe) (Rev 5)", 450, 400, Condition.LikeNew, 75, 6);
        Sold(ds, ola, per, "Pokémon Pearl", "Pokemon - Pearl Version (Europe) (Rev 5)", 250, 220, Condition.Used, 190, 12);
        Sold(ds, kari, ola, "Nintendogs: Labrador & Friends", "Nintendogs - Labrador _ Friends (Europe) (En,Fr,De,Es,It)", 60, 50, Condition.Used, 240, 30);
        Sold(ds, per, kari, "Dr Kawashima's Brain Training", "Dr Kawashima's Brain Training - How Old Is Your Brain (Europe) (En,Fr,De,Es,It,Nl)", 80, 70, Condition.Good, 170, 14);
        Sold(ds, ola, kari, "The Legend of Zelda: Phantom Hourglass", "Legend of Zelda, The - Phantom Hourglass (Europe) (En,Fr,De,Es,It)", 300, 280, Condition.LikeNew, 125, 18, 350);
        Sold(ds, kari, per, "Animal Crossing: Wild World", "Animal Crossing - Wild World (Europe) (En,Fr,De,Es,It)", 250, 230, Condition.Good, 55, 5);
        var heartGold = Active(ds, per, "Pokémon HeartGold med Pokéwalker", "Pokemon - HeartGold Version (Europe)", 2400, Condition.LikeNew, 9);
        var layton = Active(ds, kari, "Professor Layton and the Curious Village", "Professor Layton and the Curious Village (Europe) (En,Fr,De,Es,It)", 150, Condition.Good, 18);
        Active(ds, ola, "Super Mario 64 DS", "Super Mario 64 DS (Europe) (En,Fr,De,Es,It)", 150, Condition.Used, 27);
        var marioLuigi = Active(ds, per, "Mario & Luigi: Bowser's Inside Story", "Mario _ Luigi - Bowser's Inside Story (Europe) (En,Fr,De,Es,It)", 300, Condition.Good, 40, 380, 340);
        Active(ds, kari, "Mario Kart DS (komplett i eske)", "Mario Kart DS (Europe) (En,Fr,De,Es,It)", 200, Condition.LikeNew, 4);
        Removed(ds, ola, "Nintendogs: Labrador & Friends", "Nintendogs - Labrador _ Friends (Europe) (En,Fr,De,Es,It)", 50, Condition.Used, 60);

        // ---------- Wii (7 solgt, 5 til salgs) ----------
        Sold(wii, ola, per, "Wii Sports", "Wii Sports (Europe) (En,Fr,De,Es,It) (Rev 1)", 150, 130, Condition.Used, 180, 10);
        Sold(wii, kari, ola, "Wii Fit", "Wii Fit (Europe) (En,Fr,De,Es,It) (Rev 1)", 150, 140, Condition.Used, 220, 25);
        Sold(wii, per, kari, "Wii Sports Resort", "Wii Sports Resort (Europe) (En,Fr,De,Es,It)", 170, 150, Condition.Used, 95, 6);
        var nsmbWii = Sold(wii, ola, kari, "New Super Mario Bros. Wii", "New Super Mario Bros. Wii (Europe)", 250, 210, Condition.Good, 140, 16, 280);
        Sold(wii, kari, per, "Mario Kart Wii", "Mario Kart Wii (Europe)", 250, 220, Condition.Good, 65, 4);
        Sold(wii, per, ola, "Super Mario Galaxy", "Super Mario Galaxy (Europe)", 300, 290, Condition.LikeNew, 50, 3);
        Sold(wii, ola, per, "Super Smash Bros. Brawl", "Super Smash Bros. Brawl (Europe) (En,Fr,De,Es,It) (Rev 1)", 350, 320, Condition.LikeNew, 110, 9);
        Active(wii, per, "Super Mario Galaxy 2 – må bort i dag", "Super Mario Galaxy 2 (Europe)", 70, Condition.Good, 2);
        var xenoblade = Active(wii, kari, "Xenoblade Chronicles", "Xenoblade Chronicles (Europe)", 600, Condition.LikeNew, 19, 700);
        var dkcReturns = Active(wii, ola, "Donkey Kong Country Returns", "Donkey Kong Country Returns (Europe) (En,Fr,De,Es,It)", 200, Condition.Good, 12);
        Active(wii, per, "Metroid Prime 3: Corruption", "Metroid Prime 3_ Corruption (Europe)", 150, Condition.Used, 30);
        Active(wii, kari, "Mario Kart Wii (forseglet)", "Mario Kart Wii (Europe)", 400, Condition.New, 7);
        Removed(wii, ola, "Wii Sports", "Wii Sports (Europe) (En,Fr,De,Es,It) (Rev 1)", 100, Condition.Used, 45);

        // ---------- Nintendo 3DS (2 solgt, 5 til salgs) → «for lite data» ----------
        Sold(ds3, per, ola, "Mario Kart 7", "Mario Kart 7 (Europe) (En,Fr,De,Es,It,Nl,Pt,Ru)", 200, 180, Condition.Good, 85, 6);
        Sold(ds3, kari, per, "Pokémon X", "Pokemon X (Europe) (En,Ja,Fr,De,Es,It,Ko)", 300, 280, Condition.LikeNew, 65, 8);
        Active(ds3, ola, "Super Mario 3D Land", "Super Mario 3D Land (Europe) (En,Fr,De,Es,It,Nl,Pt,Ru)", 120, Condition.Used, 16);
        var newLeaf = Active(ds3, kari, "Animal Crossing: New Leaf", "Animal Crossing - New Leaf (Europe) (En,Fr,De,Es,It)", 300, Condition.LikeNew, 23);
        var linkBetween = Active(ds3, per, "The Legend of Zelda: A Link Between Worlds", "Legend of Zelda, The - A Link Between Worlds (Europe) (En,Fr,De,Es,It)", 250, Condition.Good, 33, 300);
        Active(ds3, ola, "Luigi's Mansion 2", "Luigi's Mansion 2 (Europe) (En,Fr,De,Es,It,Nl,Pt,Ru)", 220, Condition.Good, 8);
        var fireEmblem = Active(ds3, kari, "Fire Emblem: Awakening", "Fire Emblem - Awakening (Europe) (En,Fr,De,Es,It)", 450, Condition.LikeNew, 13);


        // ---------- Ekstra bud (alle statuser) ----------
        // Avslåtte bud på annonser som senere ble solgt til noen andre
        Bid(pokemonRed,     per,  800, OfferStatus.Rejected);
        Bid(linksAwakening, per,  600, OfferStatus.Rejected);
        Bid(melee,          ola,  700, OfferStatus.Rejected);
        Bid(windWaker,      kari, 550, OfferStatus.Rejected);
        Bid(nsmb,           per,  150, OfferStatus.Rejected);
        Bid(nsmbWii,        per,  150, OfferStatus.Rejected);

        // Ventende bud på aktive annonser
        Bid(pokemonYellow,    kari, 1200, OfferStatus.Pending, 30);
        Bid(pokemonRedHigh,   kari, 2000, OfferStatus.Pending);
        Bid(heartGold,        ola,  1800, OfferStatus.Pending);
        Bid(animalCrossingGc, ola,   950, OfferStatus.Pending, 20);
        Bid(xenoblade,        per,   450, OfferStatus.Pending, 10);
        Bid(layton,           ola,   120, OfferStatus.Pending);
        Bid(linkBetween,      kari,  200, OfferStatus.Pending, 20);
        Bid(fireEmblem,       per,   380, OfferStatus.Pending);

        // Trukket og avslått på aktive annonser
        Bid(pikmin,      kari,  300, OfferStatus.Withdrawn);
        Bid(kirbySealed, per,  1000, OfferStatus.Withdrawn);
        Bid(marioLuigi,  kari,  160, OfferStatus.Rejected);

        context.Listings.AddRange(listings);

        // ---------- Favoritter ----------
        context.Favorites.AddRange(
            new Favorite { Listing = animalCrossingGc, UserId = ola.Id },
            new Favorite { Listing = heartGold,        UserId = ola.Id },
            new Favorite { Listing = pokemonRedHigh,   UserId = ola.Id },
            new Favorite { Listing = xenoblade,        UserId = ola.Id },
            new Favorite { Listing = pokemonYellow,    UserId = kari.Id },
            new Favorite { Listing = dkcReturns,       UserId = kari.Id },
            new Favorite { Listing = pikmin,           UserId = per.Id },
            new Favorite { Listing = newLeaf,          UserId = per.Id },
            new Favorite { Listing = colosseum,        UserId = per.Id }
        );

        await context.SaveChangesAsync();
    }

    // Bilde-URL til coveret. Mellomrom, parenteser og apostrofer må URL-kodes.
    private static string BoxartUrl(string repo, string boxart) =>
        $"{BoxartBaseUrl}/{repo}/master/Named_Boxarts/{Uri.EscapeDataString(boxart)}.png";

    private static string Describe(string title, string console, Platform platform, Condition condition)
    {
        var definite = char.ToUpper(platform.MediumDefinite[0]) + platform.MediumDefinite[1..];

        var state = condition switch
        {
            Condition.New => "Forseglet og uåpnet.",
            Condition.LikeNew => $"Komplett i eske med manual. {definite} er i svært god stand.",
            Condition.Good => $"Med originaleske, men uten manual. {definite} er testet og fungerer.",
            Condition.Used => $"Kun {platform.Medium}, uten eske og manual. Testet og fungerer.",
            Condition.Defect => $"Selges som defekt: {platform.MediumDefinite} har skader og fungerer ikke alltid.",
            _ => string.Empty
        };

        return $"{title} til {console}. {state} Kan hentes i Oslo eller sendes med posten.";
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager, string email, string fullName, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };

            var result = await userManager.CreateAsync(user, DefaultPassword);
            if (!result.Succeeded)
                throw new InvalidOperationException(
                    $"Kunne ikke opprette {email}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }

        if (!await userManager.IsInRoleAsync(user, role))
            await userManager.AddToRoleAsync(user, role);

        return user;
    }
}