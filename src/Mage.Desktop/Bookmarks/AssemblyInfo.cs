using System.Runtime.CompilerServices;

// WP-Options: the bookmark window exposes a few internal hooks (node click / drop / search without the throttle) to its tests
[assembly: InternalsVisibleTo("Mage.Desktop.Tests")]
