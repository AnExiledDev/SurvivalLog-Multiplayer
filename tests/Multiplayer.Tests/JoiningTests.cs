using System.Text;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class JoiningTests
{
    private const string ModVersion = "0.1.0";
    private const string GameBuild = "1.1.21271";

    [Fact]
    public void A_friend_on_the_same_versions_gets_in()
    {
        Assert.Null(Joining.Answer(new Hello(ModVersion, GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: false));
    }

    [Fact]
    public void A_friend_on_another_mod_version_is_told_the_hosts_version()
    {
        var refused = Joining.Answer(new Hello("0.0.9", GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: false);

        Assert.Equal(new Refuse(RefuseReason.DifferentModVersion, ModVersion), refused);
    }

    [Fact]
    public void A_friend_on_another_game_build_is_told_the_hosts_build()
    {
        var refused = Joining.Answer(new Hello(ModVersion, "1.1.20719", "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: false);

        Assert.Equal(new Refuse(RefuseReason.DifferentGameBuild, GameBuild), refused);
    }

    [Fact]
    public void The_mod_version_is_named_first_since_the_game_build_may_follow_from_it()
    {
        var refused = Joining.Answer(new Hello("0.0.9", "1.1.20719", "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: false);

        Assert.Equal(RefuseReason.DifferentModVersion, refused?.Reason);
    }

    [Fact]
    public void A_full_game_turns_a_friend_away()
    {
        var refused = Joining.Answer(new Hello(ModVersion, GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: true);

        Assert.Equal(RefuseReason.Full, refused?.Reason);
    }

    [Fact]
    public void A_friend_whose_name_is_already_in_hears_that_before_that_the_game_is_full()
    {
        var refused = Joining.Answer(new Hello(ModVersion, GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: true, isFull: true);

        Assert.Equal(RefuseReason.NameTaken, refused?.Reason);
    }

    [Fact]
    public void A_friend_on_the_wrong_version_hears_that_before_that_their_name_is_taken()
    {
        var refused = Joining.Answer(new Hello("0.0.9", GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: true, isFull: false);

        Assert.Equal(RefuseReason.DifferentModVersion, refused?.Reason);
    }

    [Fact]
    public void A_friend_on_the_wrong_version_hears_that_even_when_the_game_is_full()
    {
        var refused = Joining.Answer(new Hello("0.0.9", GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: true);

        Assert.Equal(RefuseReason.DifferentModVersion, refused?.Reason);
    }

    [Fact]
    public void A_friend_with_the_wrong_password_is_told_so_before_anything_about_names_or_room()
    {
        var refused = Joining.Answer(new Hello(ModVersion, GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: true, isNameTaken: true, isFull: true);

        Assert.Equal(new Refuse(RefuseReason.WrongPassword, ""), refused);
    }

    [Fact]
    public void A_friend_on_the_wrong_version_hears_that_before_the_password()
    {
        var refused = Joining.Answer(new Hello("0.0.9", GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: true, isNameTaken: false, isFull: false);

        Assert.Equal(RefuseReason.DifferentModVersion, refused?.Reason);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("", "anything")]
    [InlineData("  ", "")]
    [InlineData("fox", "fox")]
    [InlineData("fox", " fox ")]
    [InlineData(" fox", "fox")]
    public void These_passwords_let_a_friend_in(string password, string given)
    {
        Assert.True(Joining.IsPasswordRight(password, given));
    }

    [Theory]
    [InlineData("fox", "")]
    [InlineData("fox", "Fox")]
    [InlineData("fox", "fox2")]
    [InlineData("fox hole", "foxhole")]
    public void These_passwords_keep_a_friend_out(string password, string given)
    {
        Assert.False(Joining.IsPasswordRight(password, given));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(Joining.ChunkBytes)]
    [InlineData(Joining.ChunkBytes + 1)]
    [InlineData(138 * 1024 + 5)]
    public void A_save_cut_into_pieces_comes_back_whole(int length)
    {
        var save = SaveOf(length);
        var assembly = SaveAssembly.For(WelcomeFor(save));
        var results = Joining.Split(save).Select(chunk => assembly!.Add(chunk)).ToList();

        Assert.All(results.SkipLast(1), result => Assert.Equal(ChunkResult.Added, result));
        Assert.Equal(ChunkResult.Complete, results[^1]);
        Assert.True(assembly!.IsComplete);
        Assert.Equal(save, assembly.Save);
    }

    [Fact]
    public void Pieces_are_no_bigger_than_asked_and_cover_the_save_in_order()
    {
        var chunks = Joining.Split(SaveOf(20), chunkBytes: 7).ToList();

        Assert.Equal(new[] { 0, 7, 14 }, chunks.Select(chunk => chunk.Offset));
        Assert.Equal(new[] { 7, 7, 6 }, chunks.Select(chunk => chunk.Bytes.Length));
    }

    [Fact]
    public void A_piece_size_below_one_byte_is_a_mistake()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Joining.Split(SaveOf(4), chunkBytes: 0).ToList());
    }

    [Fact]
    public void A_piece_out_of_order_is_turned_away_and_changes_nothing()
    {
        var save = SaveOf(30);
        var chunks = Joining.Split(save, chunkBytes: 10).ToList();
        var assembly = SaveAssembly.For(WelcomeFor(save))!;

        Assert.Equal(ChunkResult.OutOfOrder, assembly.Add(chunks[1]));
        Assert.Equal(0, assembly.Received);
        Assert.Equal(ChunkResult.Added, assembly.Add(chunks[0]));
        Assert.Equal(ChunkResult.OutOfOrder, assembly.Add(chunks[0]));
        Assert.Equal(ChunkResult.Added, assembly.Add(chunks[1]));
        Assert.Equal(ChunkResult.Complete, assembly.Add(chunks[2]));
    }

    [Fact]
    public void A_piece_running_past_the_announced_length_is_turned_away()
    {
        var save = SaveOf(10);
        var assembly = SaveAssembly.For(WelcomeFor(save))!;

        Assert.Equal(ChunkResult.PastTheEnd, assembly.Add(new SaveChunk(0, SaveOf(11))));
        Assert.Equal(0, assembly.Received);
    }

    [Fact]
    public void A_save_that_arrived_wrong_is_never_handed_over()
    {
        var save = SaveOf(100);
        var assembly = SaveAssembly.For(new Welcome(7, save.Length, Joining.Hash(save) ^ 1))!;

        Assert.Equal(ChunkResult.WrongHash, assembly.Add(new SaveChunk(0, save)));
        Assert.False(assembly.IsComplete);
        Assert.Null(assembly.Save);
    }

    [Fact]
    public void Pieces_after_the_save_is_complete_are_turned_away()
    {
        var save = SaveOf(5);
        var assembly = SaveAssembly.For(WelcomeFor(save))!;

        assembly.Add(new SaveChunk(0, save));

        Assert.Equal(ChunkResult.AlreadyComplete, assembly.Add(new SaveChunk(5, SaveOf(1))));
        Assert.Equal(save, assembly.Save);
    }

    [Fact]
    public void The_save_is_not_handed_over_before_every_piece_arrived()
    {
        var save = SaveOf(20);
        var assembly = SaveAssembly.For(WelcomeFor(save))!;

        assembly.Add(new SaveChunk(0, save[..10]));

        Assert.False(assembly.IsComplete);
        Assert.Null(assembly.Save);
        Assert.Equal(0.5f, assembly.Part);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(SaveAssembly.MostBytes + 1)]
    public void A_welcome_with_a_length_no_save_has_is_refused(int length)
    {
        Assert.Null(SaveAssembly.For(new Welcome(7, length, 0)));
    }

    [Fact]
    public void The_hash_matches_the_published_fnv_1a_values()
    {
        Assert.Equal(0xcbf29ce484222325UL, Joining.Hash(Array.Empty<byte>()));
        Assert.Equal(0xaf63dc4c8601ec8cUL, Joining.Hash(Encoding.ASCII.GetBytes("a")));
        Assert.Equal(0x85944171f73967e8UL, Joining.Hash(Encoding.ASCII.GetBytes("foobar")));
    }

    [Fact]
    public void One_changed_byte_changes_the_hash()
    {
        var save = SaveOf(1000);
        var changed = save.ToArray();

        changed[500] ^= 0x10;

        Assert.NotEqual(Joining.Hash(save), Joining.Hash(changed));
    }

    [Fact]
    public void A_friend_who_has_to_wait_is_told_how_long_and_hears_that_before_the_password()
    {
        var refused = Joining.Answer(new Hello(ModVersion, GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: true, isNameTaken: false, isFull: false, secondsLockedOut: 25);

        Assert.Equal(new Refuse(RefuseReason.TooManyTries, "25"), refused);
    }

    [Fact]
    public void A_friend_on_the_wrong_version_hears_that_before_having_to_wait()
    {
        var refused = Joining.Answer(new Hello("0.0.9", GameBuild, "Ann"), ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: false, isFull: false, secondsLockedOut: 25);

        Assert.Equal(RefuseReason.DifferentModVersion, refused?.Reason);
    }

    [Fact]
    public void A_name_that_cant_be_used_is_named_after_the_password_and_before_a_taken_name()
    {
        var hello = new Hello(ModVersion, GameBuild, "");

        Assert.Equal(RefuseReason.WrongPassword, Joining.Answer(hello, ModVersion, GameBuild, isPasswordWrong: true, isNameTaken: true, isFull: true)?.Reason);
        Assert.Equal(new Refuse(RefuseReason.NameNotAllowed, ""), Joining.Answer(hello, ModVersion, GameBuild, isPasswordWrong: false, isNameTaken: true, isFull: true));
    }

    [Theory]
    [InlineData("Ann", true)]
    [InlineData("\u5B89\u59AE", true)]
    [InlineData("Ann Lee", true)]
    [InlineData("12345678901234567890123456789012", true)]
    [InlineData("123456789012345678901234567890123", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Ann\nHost", false)]
    [InlineData("Ann\u0007", false)]
    public void A_name_is_allowed_only_when_it_shows_as_one_short_line(string name, bool isAllowed)
    {
        Assert.Equal(isAllowed, Joining.IsNameAllowed(name));
    }

    [Fact]
    public void A_name_for_the_log_has_no_control_characters_and_is_cut_when_long()
    {
        Assert.Equal("Ann?Host", Joining.ForLog("Ann\nHost"));
        Assert.Equal(new string('a', Joining.LongestName) + "...", Joining.ForLog(new string('a', 40)));
        Assert.Equal("Ann", Joining.ForLog("Ann"));
    }

    private static Welcome WelcomeFor(byte[] save) => new(7, save.Length, Joining.Hash(save));

    private static byte[] SaveOf(int length) => Enumerable.Range(0, length).Select(i => (byte)(i * 31 + 7)).ToArray();
}
