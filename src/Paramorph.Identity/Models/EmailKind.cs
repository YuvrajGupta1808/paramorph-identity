namespace Paramorph.Identity.Models;

/// <summary>What an email is for. Each kind has a limit of its own.</summary>
internal enum EmailKind
{
    /// <summary>A link to set a new password.</summary>
    PasswordLink,

    /// <summary>A link to finish a sign-up, or the note that the address already has an account.</summary>
    SignUpLink,
}
