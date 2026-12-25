using Microsoft.Xna.Framework.Content.Pipeline;
using MonoGame.Framework.Content.Pipeline.Builder;

namespace GameProject {
    /// <summary>Builds what's in the Content folder. When a file matches more than one rule, the last one wins.</summary>
    public class Builder : ContentBuilder {
        public static int Main(string[] args) {
            Builder builder = new();
            builder.Run(args);
            return builder.FailedToBuild > 0 ? 1 : 0;
        }

        public override IContentCollection GetContentCollection() {
            ContentCollection c = new();

            // Everything gets built with the default importer and processor for its file type.
            c.Include<WildcardRule>("*");

            // These get copied as they are.
            c.IncludeCopy<WildcardRule>("*.json");
            c.IncludeCopy<WildcardRule>("*.txt");
            c.IncludeCopy<WildcardRule>("*.ttf");

            // Settings for a single file go after:
            // c.Include("Graphics/mask.png", null, new TextureProcessor { PremultiplyAlpha = false });

            return c;
        }
    }
}
