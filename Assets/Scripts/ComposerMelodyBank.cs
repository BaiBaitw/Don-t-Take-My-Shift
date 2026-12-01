using System.Collections.Generic;

/// <summary>
/// Classical melody bank used by ComposerManager.
/// Note numbers map to MusicSoundManager.PlayNote(int):
///   1 = do, 2 = re, 3 = mi, 4 = fa, 5 = sol, 6 = la, 7 = ti,
///   8 = high do, 9 = high re, 10 = high mi
/// Melodies are transposed to fit this range (C major, no sharps/flats).
/// Minor-key pieces use la (6) as their home note.
/// </summary>
public static class ComposerMelodyBank
{
    public class Melody
    {
        public readonly string name;
        public readonly int[] notes;

        public Melody(string name, params int[] notes)
        {
            this.name = name;
            this.notes = notes;
        }
    }

    public static readonly List<Melody> Melodies = new List<Melody>
    {
        // ---------- Beethoven - Symphony No. 9 "Ode to Joy" ----------
        new Melody("Beethoven - Ode to Joy (1)",            3,3,4,5,5,4,3,2,1,1,2,3,3,2,2),
        new Melody("Beethoven - Ode to Joy (2)",            3,3,4,5,5,4,3,2,1,1,2,3,2,1,1),
        new Melody("Beethoven - Ode to Joy (3)",            2,2,3,1,2,3,4,3,1,2,3,4,3,2,1,2),

        // ---------- Mozart - "Ah vous dirai-je, Maman" (Twinkle) ----------
        new Melody("Mozart - Twinkle Variations (1)",       1,1,5,5,6,6,5,4,4,3,3,2,2,1),
        new Melody("Mozart - Twinkle Variations (2)",       5,5,4,4,3,3,2,5,5,4,4,3,3,2),

        // ---------- Brahms - Lullaby ----------
        new Melody("Brahms - Lullaby (1)",                  3,3,5,3,3,5,3,5,8,7,6,6,5),
        new Melody("Brahms - Lullaby (2)",                  2,3,4,2,2,3,4,2,4,7,6,5,7,8),

        // ---------- Pachelbel - Canon in D ----------
        new Melody("Pachelbel - Canon (1)",                 10,9,8,7,6,5,6,7),
        new Melody("Pachelbel - Canon (2)",                 8,7,6,5,4,3,4,2),
        new Melody("Pachelbel - Canon (Bass)",              8,5,6,3,4,1,4,5),

        // ---------- Petzold / Bach - Minuet in G ----------
        new Melody("Bach - Minuet in G (1)",                5,1,2,3,4,5,1,1),
        new Melody("Bach - Minuet in G (2)",                6,4,5,6,7,8,1,1),
        new Melody("Bach - Minuet in G (3)",                4,5,4,3,2,3,4,3,2,1),

        // ---------- Bach - Jesu, Joy of Man's Desiring ----------
        new Melody("Bach - Jesu, Joy (1)",                  1,2,3,5,4,4,6,5,5,8,7,8),
        new Melody("Bach - Jesu, Joy (2)",                  5,3,1,2,3,4,5,6,5,4,3,2,3,1),

        // ---------- Dvorak - New World Symphony, Largo ----------
        new Melody("Dvorak - New World Largo (1)",          3,5,5,3,2,1,2,3,5,3,2),
        new Melody("Dvorak - New World Largo (2)",          3,5,5,3,2,1,2,3,2,1,1),

        // ---------- Offenbach - Can-can ----------
        new Melody("Offenbach - Can-can",                   1,2,4,3,2,5,5,5,6,3,4,2),

        // ---------- Grieg - Morning Mood ----------
        new Melody("Grieg - Morning Mood (1)",              5,3,2,1,2,3,5,3,2,1,2,3),
        new Melody("Grieg - Morning Mood (2)",              2,3,5,3,5,6,3,6,5,3,2,1),

        // ---------- Mozart - Symphony No. 40 ----------
        new Melody("Mozart - Symphony No.40 (1)",           4,3,3,4,3,3,4,3,3,8),
        new Melody("Mozart - Symphony No.40 (2)",           8,7,6,6,5,4,4,3,2,2),
        new Melody("Mozart - Symphony No.40 (3)",           3,2,2,3,2,2,3,2,2,7),

        // ---------- Beethoven - Symphony No. 5 ----------
        new Melody("Beethoven - Symphony No.5",             10,10,10,8,9,9,9,7),

        // ---------- Vivaldi - Spring ----------
        new Melody("Vivaldi - Spring (1)",                  1,3,3,3,2,1,5,5,4,3),
        new Melody("Vivaldi - Spring (2)",                  3,3,3,2,1,5,5,4,3,4,5,4,3,2),

        // ---------- Grieg - In the Hall of the Mountain King ----------
        new Melody("Grieg - Hall of the Mountain King",     6,7,8,9,10,8,10,6,7,8,9,10,8,10),

        // ---------- Tchaikovsky - Swan Lake ----------
        new Melody("Tchaikovsky - Swan Lake",               10,6,7,8,9,10,8,10,8,10,6,8,6,4,6,8,6),

        // ---------- Wagner - Bridal Chorus ----------
        new Melody("Wagner - Bridal Chorus",                5,8,8,8,5,9,7,8,5,8,8,8),

        // ---------- Ravel - Bolero ----------
        new Melody("Ravel - Bolero",                        8,7,8,9,8,7,6,8,8,6,8,8,7,8,6,5,3,4,5),

        // ---------- Holst - Jupiter ----------
        new Melody("Holst - Jupiter",                       3,5,6,6,8,7,5,8,9,8,7,6,7,6,5,3),

        // ---------- Mozart - Eine kleine Nachtmusik ----------
        new Melody("Mozart - Eine kleine Nachtmusik",       5,2,5,2,5,2,5,7,9),

        // ---------- Rossini - William Tell Overture ----------
        new Melody("Rossini - William Tell",                5,5,5,5,5,5,5,5,8,9,10),

        // ---------- Mussorgsky - Pictures at an Exhibition, Promenade ----------
        new Melody("Mussorgsky - Promenade",                2,1,4,5,8,6,5,8,6,4,5,2,1),

        // ---------- Gruber - Silent Night ----------
        new Melody("Gruber - Silent Night (1)",             5,6,5,3,5,6,5,3),
        new Melody("Gruber - Silent Night (2)",             9,9,7,8,8,5,6,6,8,7,6,5,6,5,3),

        // ---------- Joy to the World (attr. Handel) ----------
        new Melody("Handel - Joy to the World (1)",         8,7,6,5,4,3,2,1),
        new Melody("Handel - Joy to the World (2)",         5,6,6,7,7,8,8,8,7,6,5,5,4,3),

        // ---------- Bach - Prelude in C ----------
        new Melody("Bach - Prelude in C",                   1,3,5,8,10,5,8,10,1,3,5,8,10,5,8,10),

        // ---------- Mozart - Piano Sonata K.545 ----------
        new Melody("Mozart - Sonata K.545",                 4,6,8,3,4,5,4),

        // ---------- Long versions (for higher difficulty) ----------
        new Melody("Beethoven - Ode to Joy (Full)",
            3,3,4,5,5,4,3,2,1,1,2,3,3,2,2,
            3,3,4,5,5,4,3,2,1,1,2,3,2,1,1),

        new Melody("Mozart - Twinkle Variations (Full)",
            1,1,5,5,6,6,5,4,4,3,3,2,2,1,
            5,5,4,4,3,3,2,5,5,4,4,3,3,2),

        new Melody("Brahms - Lullaby (Full)",
            3,3,5,3,3,5,3,5,8,7,6,6,5,
            2,3,4,2,2,3,4,2,4,7,6,5,7,8),

        new Melody("Pachelbel - Canon (Full)",
            10,9,8,7,6,5,6,7,
            8,7,6,5,4,3,4,2),

        new Melody("Bach - Minuet in G (Full)",
            5,1,2,3,4,5,1,1,
            6,4,5,6,7,8,1,1,
            4,5,4,3,2,3,4,3,2,1),

        new Melody("Bach - Jesu, Joy (Full)",
            1,2,3,5,4,4,6,5,5,8,7,8,
            5,3,1,2,3,4,5,6,5,4,3,2,3,1),

        new Melody("Grieg - Morning Mood (Full)",
            5,3,2,1,2,3,5,3,2,1,2,3,
            2,3,5,3,5,6,3,6,5,3,2,1),

        new Melody("Mozart - Symphony No.40 (Full)",
            4,3,3,4,3,3,4,3,3,8,
            8,7,6,6,5,4,4,3,2,2,
            3,2,2,3,2,2,3,2,2,7),

        new Melody("Vivaldi - Spring (Full)",
            1,3,3,3,2,1,5,5,4,3,
            3,3,3,2,1,5,5,4,3,4,5,4,3,2),

        new Melody("Gruber - Silent Night (Full)",
            5,6,5,3,5,6,5,3,
            9,9,7,8,8,5,6,6,8,7,6,5,6,5,3),
    };
}