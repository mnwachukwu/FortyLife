using Shouldly;

namespace FortyLife.Application.Tests;

public sealed class PasswordHasherTests
{
    /// <summary>Cheap work factors: these tests are about the encoding, not the cost.</summary>
    private static readonly PasswordHashingOptions Cheap = new()
    {
        MemoryKib = 1024,
        Iterations = 1,
    };

    [Test]
    public void A_password_verifies_against_its_own_hash()
    {
        var hasher = new PasswordHasher(Cheap);

        hasher.Verify("correct horse battery staple", hasher.Hash("correct horse battery staple"))
            .ShouldBeTrue();
    }

    [Test]
    public void A_wrong_password_does_not_verify()
    {
        var hasher = new PasswordHasher(Cheap);

        hasher.Verify("wrong", hasher.Hash("correct horse battery staple")).ShouldBeFalse();
    }

    [Test]
    public void The_same_password_hashes_differently_every_time()
    {
        var hasher = new PasswordHasher(Cheap);

        hasher.Hash("same").ShouldNotBe(hasher.Hash("same"));
    }

    [Test]
    public void The_hash_records_the_work_factors_it_was_made_with()
    {
        new PasswordHasher(Cheap).Hash("p").ShouldStartWith("$argon2id$v=19$m=1024,t=1,p=1$");
    }

    [Test]
    public void A_hash_made_with_weaker_settings_still_verifies()
    {
        // The reason the parameters are stored: raising them must not lock existing accounts out.
        var stored = new PasswordHasher(Cheap).Hash("unchanged");

        new PasswordHasher(new PasswordHashingOptions { MemoryKib = 4096, Iterations = 3 })
            .Verify("unchanged", stored)
            .ShouldBeTrue();
    }

    [Test]
    public void A_hash_made_with_weaker_settings_is_marked_for_rehashing()
    {
        var stored = new PasswordHasher(Cheap).Hash("p");

        new PasswordHasher(new PasswordHashingOptions { MemoryKib = 4096, Iterations = 3 })
            .NeedsRehash(stored)
            .ShouldBeTrue();
    }

    [Test]
    public void A_hash_made_with_the_current_settings_is_not_marked_for_rehashing()
    {
        var hasher = new PasswordHasher(Cheap);

        hasher.NeedsRehash(hasher.Hash("p")).ShouldBeFalse();
    }

    [TestCase("")]
    [TestCase("not a hash")]
    [TestCase("$argon2id$v=19$m=1024,t=1$c2FsdA$aGFzaA")]
    [TestCase("$argon2i$v=19$m=1024,t=1,p=1$c2FsdA$aGFzaA")]
    [TestCase("$argon2id$v=16$m=1024,t=1,p=1$c2FsdA$aGFzaA")]
    [TestCase("$argon2id$v=19$m=0,t=1,p=1$c2FsdA$aGFzaA")]
    [TestCase("$argon2id$v=19$m=1024,t=1,p=1$$aGFzaA")]
    [TestCase("$argon2id$v=19$m=1024,t=1,p=1$!!!!$aGFzaA")]
    public void A_stored_value_that_is_not_a_hash_is_refused_rather_than_throwing(string stored)
    {
        new PasswordHasher(Cheap).Verify("p", stored).ShouldBeFalse();
    }

    [Test]
    public void An_unreadable_stored_value_is_marked_for_rehashing()
    {
        new PasswordHasher(Cheap).NeedsRehash("not a hash").ShouldBeTrue();
    }

    [Test]
    public void The_shipped_settings_are_OWASP_minimums()
    {
        var shipped = new PasswordHashingOptions();

        shipped.MemoryKib.ShouldBe(19456);
        shipped.Iterations.ShouldBe(2);
        shipped.Parallelism.ShouldBe(1);
    }

    [Test]
    public void The_shipped_settings_hash_and_verify()
    {
        var hasher = new PasswordHasher();

        hasher.Verify("shipped", hasher.Hash("shipped")).ShouldBeTrue();
    }
}
