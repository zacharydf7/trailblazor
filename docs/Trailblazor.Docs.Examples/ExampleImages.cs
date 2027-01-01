namespace Trailblazor.Docs.Examples;

// Pictures the examples show, drawn inline so they need no image file.
public static class ExampleImages
{
    public const string Trail = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 160 90'%3E"
        + "%3Crect width='160' height='90' fill='%23cfe3f5'/%3E%3Cpath d='M0 70 50 30 90 60 120 40 160 65V90H0z' "
        + "fill='%235f8f6b'/%3E%3Cpath d='M70 90q10-20 30-25t25-25' stroke='%23e9d7a8' stroke-width='4' "
        + "fill='none'/%3E%3C/svg%3E";

    public const string Portrait = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'%3E"
        + "%3Crect width='64' height='64' fill='%23f2c9a0'/%3E%3Ccircle cx='32' cy='26' r='12' fill='%238a5a3b'/%3E"
        + "%3Cpath d='M10 64c2-14 11-20 22-20s20 6 22 20z' fill='%233d6b8f'/%3E%3C/svg%3E";
}

// Documents the examples show, from this project's static files. Samples/generate.mjs writes them.
public static class ExampleDocuments
{
    public const string TrailGuide = "_content/Trailblazor.Docs.Examples/trail-guide.pdf";

    // The same guide, protected with the password "ridge".
    public const string ProtectedTrailGuide = "_content/Trailblazor.Docs.Examples/protected-trail-guide.pdf";

    public const string Invoice = "_content/Trailblazor.Docs.Examples/invoice.pdf";

    public const string RentalAgreement = "_content/Trailblazor.Docs.Examples/rental-agreement.pdf";

    public const string TrailMap = "_content/Trailblazor.Docs.Examples/trail-map.pdf";

    // A document that isn't there, for the example of one that can't open.
    public const string MissingGuide = "_content/Trailblazor.Docs.Examples/missing-guide.pdf";
}
