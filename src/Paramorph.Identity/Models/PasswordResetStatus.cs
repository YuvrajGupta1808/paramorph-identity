namespace Paramorph.Identity.Models;

/// <summary>What happened when somebody chose a password through a link.</summary>
internal enum PasswordResetStatus
{
    /// <summary>The link is wrong, too old, or was used before.</summary>
    LinkNotValid,

    /// <summary>The password is too short, too long, common, or the person's own address.</summary>
    PasswordNotAllowed,

    /// <summary>The password is set, and the person is signed in.</summary>
    PasswordSet,
}
