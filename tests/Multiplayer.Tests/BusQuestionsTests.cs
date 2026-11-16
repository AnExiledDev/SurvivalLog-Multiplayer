using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BusQuestionsTests
{
    private static BusCall QuickStore(long box = 0) =>
        new(3059, box, "QuickStore", new BusValue[] { new IntValue(box), new CallbackValue(0) });

    private static BusValue[] Count(int count) => new BusValue[] { new IntValue(count) };

    [Fact]
    public void Equal_values_have_the_same_fingerprint_even_in_different_lists()
    {
        var one = new BusValue[] { new ItemsValue(new BusValue[] { new IntValue(1), new TextValue("a") }) };
        var other = new BusValue[] { new ItemsValue(new BusValue[] { new IntValue(1), new TextValue("a") }) };

        Assert.Equal(BusWire.Fingerprint(one), BusWire.Fingerprint(other));
        Assert.NotEqual(BusWire.Fingerprint(one), BusWire.Fingerprint(Count(1)));
    }

    [Fact]
    public void The_first_time_a_screen_asks_there_is_no_answer_and_the_question_is_new()
    {
        var answers = new HostAnswers();

        Assert.Equal(new HostAnswer(null, IsNew: true), answers.Ask(QuickStore()));
    }

    [Fact]
    public void Asking_again_before_the_host_answers_does_not_send_the_question_twice()
    {
        var answers = new HostAnswers();
        answers.Ask(QuickStore());

        Assert.Equal(new HostAnswer(null, IsNew: false), answers.Ask(QuickStore()));
    }

    [Fact]
    public void Once_the_host_answers_the_screen_gets_the_hosts_answer()
    {
        var answers = new HostAnswers();
        answers.Ask(QuickStore());

        answers.Heard(new BusAnswer(QuickStore(), Count(4)));

        Assert.Equal(BusTests.Describe(Count(4)), BusTests.Describe(Answer(answers, QuickStore())));
    }

    [Fact]
    public void A_newer_answer_from_the_host_replaces_the_old_one()
    {
        var answers = new HostAnswers();
        answers.Ask(QuickStore());
        answers.Heard(new BusAnswer(QuickStore(), Count(4)));

        answers.Heard(new BusAnswer(QuickStore(), Count(0)));

        Assert.Equal(BusTests.Describe(Count(0)), BusTests.Describe(Answer(answers, QuickStore())));
    }

    [Fact]
    public void The_same_question_about_another_box_has_its_own_answer()
    {
        var answers = new HostAnswers();
        answers.Ask(QuickStore(box: 1));
        answers.Ask(QuickStore(box: 2));

        answers.Heard(new BusAnswer(QuickStore(box: 1), Count(4)));

        Assert.Equal(BusTests.Describe(Count(4)), BusTests.Describe(Answer(answers, QuickStore(box: 1))));
        Assert.Null(answers.Ask(QuickStore(box: 2)).Answer);
    }

    [Fact]
    public void An_answer_to_a_question_the_friend_never_asked_is_ignored()
    {
        var answers = new HostAnswers();

        answers.Heard(new BusAnswer(QuickStore(), Count(4)));

        Assert.True(answers.Ask(QuickStore()).IsNew);
    }

    [Fact]
    public void Past_the_limit_the_oldest_question_is_dropped_and_asked_again_when_the_screen_needs_it()
    {
        var answers = new HostAnswers();
        answers.Ask(QuickStore(box: 0));
        answers.Heard(new BusAnswer(QuickStore(box: 0), Count(4)));

        for (var box = 1; box <= HostAnswers.MostQuestions; box++) answers.Ask(QuickStore(box));

        Assert.Equal(new HostAnswer(null, IsNew: true), answers.Ask(QuickStore(box: 0)));
    }

    [Fact]
    public void Clearing_forgets_every_answer()
    {
        var answers = new HostAnswers();
        answers.Ask(QuickStore());
        answers.Heard(new BusAnswer(QuickStore(), Count(4)));

        answers.Clear();

        Assert.True(answers.Ask(QuickStore()).IsNew);
    }

    [Fact]
    public void The_host_answers_a_new_question_on_the_next_frame_even_with_nothing_else_to_send()
    {
        var questions = new FriendQuestions();
        questions.Ask(new[] { QuickStore() });

        var due = Assert.Single(questions.Due(isSending: false));

        Assert.Equal(BusTests.Describe(QuickStore()), BusTests.Describe(due.Question));
    }

    [Fact]
    public void An_answered_question_waits_until_something_goes_to_the_friend_that_could_change_it()
    {
        var questions = new FriendQuestions();
        questions.Ask(new[] { QuickStore() });
        questions.Due(isSending: false);

        Assert.Empty(questions.Due(isSending: false));
        Assert.Single(questions.Due(isSending: true));
    }

    [Fact]
    public void Only_an_answer_that_changed_goes_to_the_friend_again()
    {
        var asked = new AskedQuestion(QuickStore());

        Assert.True(asked.Remember(Count(4)));
        Assert.False(asked.Remember(Count(4)));
        Assert.True(asked.Remember(Count(0)));
    }

    [Fact]
    public void A_question_the_friend_asks_again_is_answered_again_even_when_the_answer_is_the_same()
    {
        var questions = new FriendQuestions();
        questions.Ask(new[] { QuickStore() });
        Assert.True(Assert.Single(questions.Due(isSending: false)).Remember(Count(4)));

        questions.Ask(new[] { QuickStore() });

        Assert.True(Assert.Single(questions.Due(isSending: false)).Remember(Count(4)));
    }

    [Fact]
    public void The_host_drops_the_same_oldest_question_the_friend_drops()
    {
        var questions = new FriendQuestions();

        for (var box = 0; box <= HostAnswers.MostQuestions; box++) questions.Ask(new[] { QuickStore(box) });

        var due = questions.Due(isSending: true);
        Assert.Equal(HostAnswers.MostQuestions, due.Count);
        Assert.DoesNotContain(due, asked => asked.Question.Entity == 0);
    }

    [Fact]
    public void Clearing_the_hosts_questions_stops_answering_them()
    {
        var questions = new FriendQuestions();
        questions.Ask(new[] { QuickStore() });

        questions.Clear();

        Assert.Empty(questions.Due(isSending: true));
    }

    private static IReadOnlyList<BusValue> Answer(HostAnswers answers, BusCall question) =>
        answers.Ask(question).Answer ?? throw new Xunit.Sdk.XunitException("no answer from the host was kept");
}
