using System.Collections.Generic;

namespace MirrorRun
{
    // The story is told in short spoken lines. Mina and Eli can't hear each other,
    // but their lines keep answering each other anyway: two monologues that become a conversation.
    //
    // Voice files go in Assets/MirrorRun/Resources/Voice/<id> (wav/mp3/ogg). If a file is missing,
    // the subtitle still shows, so the game never breaks.
    public class Line
    {
        public string id; public bool eli; public string text; public float pause;
        public Line(string id, bool eli, string text, float pause = 0.35f) { this.id = id; this.eli = eli; this.text = text; this.pause = pause; }
    }

    public static class Story
    {
        const bool M = false, E = true;

        public static readonly Dictionary<string, Line[]> Scenes = new Dictionary<string, Line[]>
        {
            // PROLOGUE: how they were separated. They were pulling in opposite directions
            // when the lightning hit, and that is why they still move opposite ways.
            ["pro1"] = new[] { new Line("m_pro1", M, "The night of the big storm, all the lights went out. Eli wasn't scared. I was.", 0.5f) },
            ["pro2"] = new[] { new Line("e_pro2", E, "Mina, come look! The sky is cracking open!", 0.3f) },
            ["pro3"] = new[] { new Line("m_pro3", M, "Eli, get away from the window! Come back!", 0.2f) },
            ["pro4"] = new[] { new Line("e_pro4", E, "Let go! I just want to see!", 0.1f) },
            ["pro5"] = new[] { new Line("m_pro5", M, "I'm not letting go!", 0.05f) },
            ["intro"] = new[] {
                new Line("m_intro1", M, "Eli? Eli! I was holding your hand. I was holding it!"),
                new Line("e_intro1", E, "Mina? It's so dark... why is everything upside down?"),
            },
            ["L1"] = new[] {
                new Line("m_l1", M, "It's our house... but it's too bright. Like a summer that never ends."),
                new Line("e_l1", E, "Our house. But cold. Like nobody's lived here in years."),
            },
            ["L1_win"] = new[] {
                new Line("m_l1win", M, "Did you feel that? The thread... it pulled."),
            },
            ["L2"] = new[] {
                new Line("e_l2", E, "Every time I step forward, something pulls me back."),
                new Line("m_l2", M, "It's like you're walking away from me. But you're not... are you?"),
            },
            ["L3"] = new[] {
                new Line("m_l3", M, "Mum's kitchen. Careful, Eli. You always touch the knives."),
                new Line("e_l3", E, "Jump first, then dash! Like when we raced down the hall."),
            },
            ["L4"] = new[] {
                new Line("e_l4", E, "A lever. If I pull it... does a door open for you?"),
                new Line("m_l4", M, "A door just opened by itself. Was that you?"),
            },
            ["L5"] = new[] {
                new Line("m_l5", M, "You were always scared of heights."),
                new Line("e_l5", E, "Then I'll light the way. You did it for me. Every night."),
            },
            ["L6"] = new[] {
                new Line("m_l6", M, "These streets feel different. Like the walls are thinner here."),
            },
            ["rift"] = new[] {
                new Line("e_rift", E, "Mina... we're walking the same way. For the first time."),
                new Line("m_rift", M, "I can feel you. Right beside me."),
            },
            ["L7"] = new[] {
                new Line("m_l7", M, "The storm is back! Don't stop, Eli. Run!"),
                new Line("e_l7", E, "I won't let go. I promise I won't let go."),
            },
            ["L8"] = new[] {
                new Line("e_l8", E, "There. The light in the middle."),
                new Line("m_l8", M, "Come home, Eli."),
            },
            ["mem1"] = new[] { new Line("e_mem1", E, "Your shoes were always next to mine. Even when we fought.") },
            ["mem2"] = new[] { new Line("m_mem2", M, "You blew out my candle by accident. I pretended to be mad.") },
            ["mem3"] = new[] { new Line("e_mem3", E, "You said if the thunder came, we just hold on. That's all.") },
            ["mem4"] = new[] { new Line("m_mem4", M, "You drew your hand on the window. I drew mine on the other side.") },
            ["end1"] = new[] { new Line("e_end1", E, "I thought you let go.", 0.6f) },
            ["end2"] = new[] { new Line("m_end2", M, "I didn't let go.", 0.3f) },
            ["end3"] = new[] { new Line("m_end3", M, "I just moved the other way.", 0.8f) },
            ["end4"] = new[] { new Line("e_end4", E, "...So did I.", 0.6f) },
            ["secret"] = new[] { new Line("e_secret", E, "Two pairs of shoes by the front door. Both of them dry.") },
            ["mina_fell"] = new[] { new Line("e_call1", E, "Mina?!") },
            ["mina_fell2"] = new[] { new Line("e_call2", E, "Mina, where did you go?") },
            ["eli_fell"] = new[] { new Line("m_call1", M, "Eli!") },
            ["eli_fell2"] = new[] { new Line("m_call2", M, "Eli, hold on!") },
        };

        // Memory interlude index -> scene key
        public static string MemoryScene(int i) => "mem" + i;
    }
}
