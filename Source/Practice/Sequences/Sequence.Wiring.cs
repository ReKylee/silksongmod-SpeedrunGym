using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Events;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Practice.Sequences;

internal sealed partial class Sequence {
	private readonly HashSet<Control> observedControls = [];

	private readonly HashSet<Signal> signals = [];
	private List<Sequence>? branches;
	private Participation participation;
	private Sequence? source;

	private bool Connected => participation != Participation.Off;
	internal bool Tracked => participation == Participation.Tracking;

	// Signal handlers

	internal void On<T>(Signal<T> signal, Action<T> handler) => Subscribe(signal, handler, false);

	internal void On<T>(Signal<T> signal, Action<T> handler, bool continuation) =>
		Subscribe(signal, handler, continuation);

	internal void On<T>(Signal<T> signal, Action<T> handler, Prompt prompt, params Prompt[] prompts) {
		observedControls.UnionWith(ControlsIn(prompts.Prepend(prompt)));
		Subscribe(signal, handler, false);
	}

	internal void CancelOn<T>(Signal<T> signal) => On(signal, _ => CancelBranch());

	internal void CancelOn<T>(Signal<T> signal, Prompt prompt, params Prompt[] prompts) =>
		On(signal, _ => CancelBranch(), prompt, prompts);

	private void Subscribe<T>(Signal<T> signal, Action<T> handler, bool continuation) {
		signals.Add(signal);
		signal.Listen(WhileConnected(handler), continuation);
	}

	private Action<T> WhileConnected<T>(Action<T> handler) => value => {
		if (Connected) handler(value);
	};

	// Connection

	internal void Connect(HashSet<Control> controls) {
		// Branches go first: an active branch keeps its parent observing.
		bool branchActive = ConnectBranches(controls);
		bool eligible = session.Enabled && Missing == Ability.None;
		SetParticipation(Decide(
								eligible && Technique?.Enabled == true,
								(eligible && session.Pin == this) || branchActive));

		if (Connected)
			controls.UnionWith(observedControls.Concat(ControlsIn(steps.SelectMany(step => step.Prompts))));
	}

	private bool ConnectBranches(HashSet<Control> controls) {
		if (branches == null) return false;
		bool anyActive = false;
		foreach (Sequence branch in branches) {
			branch.Connect(controls);
			anyActive |= branch.Connected;
		}

		return anyActive;
	}

	private static Participation Decide(bool scored, bool observed) =>
		scored ? Participation.Tracking :
		observed ? Participation.Observing :
		Participation.Off;

	private void SetParticipation(Participation next) {
		if (next == participation) return;

		int listeners = (next != Participation.Off ? 1 : 0) - (Connected ? 1 : 0);
		int scorers = (next == Participation.Tracking ? 1 : 0) - (Tracked ? 1 : 0);
		foreach (Signal signal in signals) signal.Change(listeners, scorers);
		participation = next;
	}

	private static IEnumerable<Control> ControlsIn(IEnumerable<Prompt> prompts) =>
		prompts.Select(prompt => prompt.Key).OfType<Control>();

	// Steps

	internal Step<T> Start<T>(Signal<T> signal, params Prompt[] prompts) =>
		Listen(signal, prompts, Stage.Start, Ability.None);

	internal Step<T> Start<T>(Signal<T> signal, Ability requires, params Prompt[] prompts) =>
		Listen(signal, prompts, Stage.Start, requires);

	internal void Note(string text) => Add(new Step([Prompt.Note(text)], steps.Count, Requires));

	internal Step<T> Listen<T>(Signal<T> signal, Prompt[] prompts, Stage stage, Ability signalRequires) {
		bool mandatory = stage != Stage.Optional;
		Ability requires = mandatory ? Requires | signalRequires | RequirementsOf(prompts) : Requires;
		Step<T> step = new(this, stage, required, prompts, steps.Count, requires);
		Add(step);
		if (mandatory) required |= step.Mask;
		On(signal, step.Receive, stage == Stage.Next);
		return step;
	}

	private static Ability RequirementsOf(Prompt[] prompts) =>
		ControlsIn(prompts).Aggregate(Ability.None, (all, control) => all | control.Requires);

	private void Add(Step step) {
		if (steps.Count == 64) throw new InvalidOperationException($"Too many steps in {Id}.");
		steps.Add(step);
	}

	// Branching

	internal Step<T> From<T>(Step<T> prefix, params (Step Step, Prompt[] Prompts)[] cues) {
		Sequence parent = prefix.Sequence;
		if (steps.Count != 0 || parent.session != session || parent == this)
			throw new InvalidOperationException("Continue from a step in the same session.");

		source = parent;
		(parent.branches ??= []).Add(this);
		// Only inherit the requirements and measurements up to the chosen step.
		inherited = prefix.Mask | (prefix.Mask - 1);
		CopyPrefix(parent, prefix, cues);

		Step<T> start = new(this, Stage.Start, 0, PromptsFor(prefix, cues), steps.Count,
							prerequisites | prefix.Requires) {
			Targets = prefix.Targets
		};
		Add(start);
		required = start.Mask;
		prefix.Continue(WhileConnected<T>(start.Receive));
		return start;
	}

	// Copies the parent's steps up to and including the prefix.
	private void CopyPrefix(Sequence parent, Step prefix, (Step Step, Prompt[] Prompts)[] cues) {
		foreach (Step step in parent.steps) {
			if (Technique != null) step.Targets?.Invoke(Technique.Timing);
			if (step == prefix) break;
			Prompt[] prompts = PromptsFor(step, cues);
			Add(prompts == step.Prompts
					? step
					: new Step(prompts, steps.Count, step.Requires) { Targets = step.Targets });
		}
	}

	private static Prompt[] PromptsFor(Step step, (Step Step, Prompt[] Prompts)[] cues) =>
		cues.FirstOrDefault(cue => cue.Step == step).Prompts ?? step.Prompts;

	private enum Participation {
		Off,
		Observing,
		Tracking
	}
}
