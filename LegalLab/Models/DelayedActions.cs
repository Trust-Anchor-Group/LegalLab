using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Waher.Runtime.Timing;

namespace LegalLab.Models
{
	/// <summary>
	/// Static class managing delayed actions.
	/// </summary>
	public static class DelayedActions
	{
		private static readonly Scheduler scheduler = new();
		private static readonly HashSet<IDelayedAction> pendingActions = [];

		/// <summary>
		/// Queues a delayed action. If previously queued, previously queued item will be removed.
		/// </summary>
		/// <param name="Action">Action to execute.</param>
		/// <param name="When">When action is scheduled to execute.</param>
		public static void Add(IDelayedAction Action, DateTime When)
		{
			lock (pendingActions)
			{
				RemoveLocked(Action);

				Action.ScheduledFor = scheduler.Add(When, ExecuteAction, Action);
				pendingActions.Add(Action);
			}
		}

		/// <summary>
		/// Removes a delayed action
		/// </summary>
		/// <param name="Action">Action to remove.</param>
		public static void Remove(IDelayedAction Action)
		{
			lock (pendingActions)
			{
				RemoveLocked(Action);
			}
		}

		private static void RemoveLocked(IDelayedAction Action)
		{
			if (pendingActions.Remove(Action))
			{
				scheduler.Remove(Action.ScheduledFor);
				Action.ScheduledFor = DateTime.MinValue;
			}
		}

		private static async Task ExecuteAction(object P)
		{
			IDelayedAction Action = (IDelayedAction)P;

			lock (pendingActions)
			{
				pendingActions.Remove(Action);
				Action.ScheduledFor = DateTime.MinValue;
			}

			await Action.Action();
		}

		/// <summary>
		/// Saves property values that are waiting to be saved. Called when the application is closed. Changes made just before
		/// would be lost otherwise.
		/// </summary>
		public static async Task SavePending()
		{
			IDelayedAction[] Actions;

			lock (pendingActions)
			{
				Actions = [.. pendingActions];
			}

			foreach (IDelayedAction Action in Actions)
			{
				if (Action is IPersistedProperty Property)
					await Property.Save();
			}
		}
	}
}
