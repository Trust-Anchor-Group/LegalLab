using LegalLab.Dialogs.Prompt;
using LegalLab.Models;
using LegalLab.Models.Design;
using LegalLab.Models.Events;
using LegalLab.Models.Items;
using LegalLab.Models.Network;
using LegalLab.Models.Script;
using LegalLab.Models.Window;
using LegalLab.Models.XmlEditor;
using LegalLab.Tabs;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using Waher.Events;
using Waher.Events.Files;
using Waher.Events.Persistence;
using Waher.Persistence;
using Waher.Persistence.Files;
using Waher.Runtime.Inventory;
using Waher.Runtime.Inventory.Loader;
using Waher.Runtime.Collections;

namespace LegalLab
{
	/// <summary>
	/// Delegate for GUI update methods with parameter.
	/// </summary>
	public delegate Task GuiDelegate();

	/// <summary>
	/// Delegate for GUI update methods with parameter.
	/// </summary>
	/// <param name="Parameter">Parameter</param>
	public delegate Task GuiDelegateWithParameter(object Parameter);

	/// <summary>
	/// Interaction logic for MainWindow.xaml
	/// </summary>
	public partial class MainWindow : Window
	{
		private const int maxHiddenTime = 1000;     // Milliseconds
		private const int maxUpdateTime = 50;       // Milliseconds

		internal static MainWindow currentInstance = null;
		private static readonly LinkedList<GuiUpdateTask> guiUpdateQueue = new();
		private static readonly LinkedList<Action> dialogQueue = new();
		private static string appDataFolder;
		private static string databaseFolder;
		private static string eventsFolder;
		private static FilesProvider database;
		private static WindowSizeModel windowSizeModel;
		private static NetworkModel networkModel;
		private static DesignModel designModel;
		private bool shown = false;

		public MainWindow()
		{
			currentInstance = this;

			appDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LegalLab");

			Task.Run(this.Initialize);              // GUI updates it requests are made when the constructor has finished.

			this.Visibility = Visibility.Hidden;    // Shown when its size and position are known.
			this.InitializeComponent();

			this.TabControl.IsEnabled = false;      // Enabled when the view models have been started.
			this.Cursor = Cursors.AppStarting;

			Log.Register(new ListViewEventSink(new ItemFeed<LogItem>(this.EventsTab.EventListView, 1000)));

			// If it takes time to start, the window shows what is being done.

			Task.Delay(maxHiddenTime).ContinueWith((_) =>
				this.Dispatcher.BeginInvoke(new Action(this.ShowWindow)), TaskScheduler.Default);
		}

		private void ShowWindow()
		{
			if (!this.shown)
			{
				this.shown = true;
				this.Visibility = Visibility.Visible;
			}
		}

		#region Initialization & Setup

		/// <summary>
		/// Initializes the application. This may take time, especially if the database has to be repaired. It is therefore not
		/// done by the GUI thread.
		/// </summary>
		private async Task Initialize()
		{
			try
			{
				ShowStatus("Starting...");

				Log.RegisterAlertExceptionType(true,
					typeof(OutOfMemoryException),
					typeof(StackOverflowException),
					typeof(AccessViolationException),
					typeof(InsufficientMemoryException));

				Log.RegisterExceptionToUnnest(typeof(System.Runtime.InteropServices.ExternalException));
				Log.RegisterExceptionToUnnest(typeof(System.Security.Authentication.AuthenticationException));

				// Implementation Inventory. Used by persistence, networking and scripting modules.

				TypesLoader.Initialize();   // Makes an inventory of all assemblies in project.

				// Setting up internal encrypted object Database

				ShowStatus("Opening database...");

				databaseFolder = Path.Combine(appDataFolder, "Data");
				if (!Directory.Exists(databaseFolder))
					Directory.CreateDirectory(databaseFolder);

				database = await FilesProvider.CreateAsync(databaseFolder, "Default", 8192, 10000, 8192, Encoding.UTF8, 10000, this.GetFileEncryptionKeys);
				await database.RepairIfInproperShutdown(string.Empty);

				Database.Register(database);

				TaskCompletionSource<bool>[] WaitingTasks;

				lock (waitingForDb)
				{
					WaitingTasks = [.. waitingForDb];
					waitingForDb.Clear();
				}

				foreach (TaskCompletionSource<bool> Task in WaitingTasks)
					Task.TrySetResult(true);

				// Event logs

				eventsFolder = Path.Combine(appDataFolder, "Events");
				if (!Directory.Exists(eventsFolder))
					Directory.CreateDirectory(eventsFolder);

				Log.Register(new PersistedEventLog(90));
				Log.Register(new XmlFileEventSink("XML File Event Log", Path.Combine(eventsFolder, "Event Log %YEAR%-%MONTH%-%DAY%T%HOUR%.xml"), 7));

				// Modules

				ShowStatus("Starting modules...");
				await Types.StartAllModules(10000);

				// View Models

				await await this.Dispatcher.InvokeAsync(this.StartModels);
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
				ShowStatus("Unable to start.");
				ErrorBox("Unable to start: " + ex.Message);
			}
		}

		/// <summary>
		/// Creates and starts the view models. Called from the GUI thread.
		/// </summary>
		private async Task StartModels()
		{
			windowSizeModel = await InstantiateModel<WindowSizeModel>(this.WindowState, this.Left, this.Top, this.Width, this.Height, this.TabControl.SelectedIndex);
			networkModel = await InstantiateModel<NetworkModel>();
			designModel = await InstantiateModel<DesignModel>();
			await InstantiateModel<ScriptModel>(this.ScriptTab.HistoryPanel, this.ScriptTab.InputEdit);
			await InstantiateModel<XmlEditorModel>(this.XmlEditorTab.VisualizationViewer);

			this.TabControl.IsEnabled = true;
			this.Cursor = null;
			ShowStatus(string.Empty);
			this.ShowWindow();

			// The window can be used while the connection is being made.

			if (networkModel.ConnectOnStartup)
				_ = networkModel.ExecuteConnect();
		}

		private static readonly ChunkedList<TaskCompletionSource<bool>> waitingForDb = [];

		/// <summary>
		/// Waits to the database to be configured.
		/// </summary>
		/// <returns></returns>
		public static Task WaitForDB()
		{
			lock (waitingForDb)
			{
				if (Database.HasProvider)
					return Task.CompletedTask;

				TaskCompletionSource<bool> Result = new();
				waitingForDb.Add(Result);

				return Result.Task;
			}
		}

		/// <summary>
		/// Instantiates a view model.
		/// </summary>
		/// <typeparam name="T">Type of view model</typeparam>
		/// <param name="Arguments">Optional list of arguments.</param>
		/// <returns>Instantiated view model.</returns>
		public static async Task<T> InstantiateModel<T>(params object[] Arguments)
			where T : Model
		{
			T Result = Types.InstantiateDefault<T>(false, Arguments);

			if (!Result.Started)
			{
				if (Result is PersistedModel P)
					await P.Load();

				await Result.Start();
			}

			return Result;
		}

		protected override void OnClosed(EventArgs e)
		{
			base.OnClosed(e);

			// The connection and all modules, including the database, are stopped by another thread, as the GUI thread waits for them.

			Task.Run(Stop).Wait(20000);
		}

		private static async Task Stop()
		{
			try
			{
				await DelayedActions.SavePending();

				if (networkModel is not null)
					await Task.WhenAny(networkModel.DisposeClient(), Task.Delay(2000));
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}

			await Types.StopAllModules();
			await Log.TerminateAsync();
		}

		/// <summary>
		/// Delegate for custom key callback methods.
		/// </summary>
		/// <param name="FileName">Name of file.</param>
		/// <returns>A pair of (Key, IV).</returns>
		private Task<KeyValuePair<byte[], byte[]>> GetFileEncryptionKeys(string FileName)
		{
			string KeyName = FileName + ".key";
			byte[] Entropy = Encoding.UTF8.GetBytes(FileName);
			byte[] Protected;
			byte[] Data;

			if (File.Exists(KeyName))
				Protected = File.ReadAllBytes(KeyName);
			else
			{
				using RandomNumberGenerator Rnd = RandomNumberGenerator.Create();
				Data = new byte[32 + 16];
				Rnd.GetBytes(Data);
				Protected = ProtectedData.Protect(Data, Entropy, DataProtectionScope.CurrentUser);
				File.WriteAllBytes(KeyName, Protected);
			}

			Data = ProtectedData.Unprotect(Protected, Entropy, DataProtectionScope.CurrentUser);

			byte[] Key = new byte[32];
			byte[] IV = new byte[16];

			Array.Copy(Data, 0, Key, 0, 32);
			Array.Copy(Data, 32, IV, 0, 16);

			return Task.FromResult(new KeyValuePair<byte[], byte[]>(Key, IV));
		}

		/// <summary>
		/// Window Size model
		/// </summary>
		public static WindowSizeModel WindowSizeModel => windowSizeModel;

		/// <summary>
		/// Network model
		/// </summary>
		public static NetworkModel NetworkModel => networkModel;

		/// <summary>
		/// Design model
		/// </summary>
		public static DesignModel DesignModel => designModel;

		#endregion

		#region Standard UI

		/// <summary>
		/// Displays an error message on the screen, on the main UI thread.
		/// </summary>
		/// <param name="ErrorMessage">Error message</param>
		public static void ErrorBox(string ErrorMessage)
		{
			MessageBox(ErrorMessage, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
		}

		/// <summary>
		/// Displays a success message on the screen, on the main UI thread.
		/// </summary>
		/// <param name="Message">Success message</param>
		public static void SuccessBox(string Message)
		{
			MessageBox(Message, "Success", MessageBoxButton.OK, MessageBoxImage.Information);
		}

		/// <summary>
		/// Displays a status message on the screen, on the main UI thread.
		/// </summary>
		/// <param name="Message">Status message</param>
		public static void ShowStatus(string Message)
		{
			UpdateGui(() =>
			{
				currentInstance.Status.Content = Message;
				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Displays a message box on the screen, on the main UI thread.
		/// </summary>
		/// <param name="Text">Text message</param>
		/// <param name="Caption">Caption text</param>
		/// <param name="Button">Button text</param>
		/// <param name="Icon">Icon to display</param>
		/// <returns>Button pressed.</returns>
		public static Task<MessageBoxResult> MessageBox(string Text, string Caption, MessageBoxButton Button, MessageBoxImage Icon)
		{
			return MessageBox(Text, Caption, Button, Icon, MessageBoxResult.None);
		}

		/// <summary>
		/// Displays a message box on the screen, on the main UI thread.
		/// </summary>
		/// <param name="Text">Text message</param>
		/// <param name="Caption">Caption text</param>
		/// <param name="Button">Button text</param>
		/// <param name="Icon">Icon to display</param>
		/// <param name="DefaultResult">Button selected by default.</param>
		/// <returns>Button pressed.</returns>
		public static Task<MessageBoxResult> MessageBox(string Text, string Caption, MessageBoxButton Button, MessageBoxImage Icon,
			MessageBoxResult DefaultResult)
		{
			return ShowModal(() => System.Windows.MessageBox.Show(DialogOwner, Text, Caption, Button, Icon, DefaultResult));
		}

		/// <summary>
		/// Window to show dialogs in front of: The main window, or the dialog currently open.
		/// </summary>
		public static Window DialogOwner
		{
			get
			{
				Window Result = currentInstance;
				bool Found;

				do
				{
					Found = false;

					foreach (Window Owned in Result.OwnedWindows)
					{
						if (Owned.IsVisible && Owned.GetType().Assembly == typeof(MainWindow).Assembly)
						{
							Result = Owned;
							Found = true;
							break;
						}
					}
				}
				while (Found);

				return Result;
			}
		}

		/// <summary>
		/// Asks the user to confirm an action. The answer No is selected by default.
		/// </summary>
		/// <param name="Question">Question to ask.</param>
		/// <returns>If the user answered yes.</returns>
		public static async Task<bool> Confirm(string Question)
		{
			return await MessageBox(Question, "Confirm", MessageBoxButton.YesNoCancel, MessageBoxImage.Question,
				MessageBoxResult.No) == MessageBoxResult.Yes;
		}

		/// <summary>
		/// Shows a modal dialog on the main UI thread. Dialogs are shown one at a time, in the order they are requested. They are
		/// not shown in the queue used by <see cref="UpdateGui(GuiDelegate)"/>, so the GUI continues to be updated while a dialog
		/// is open. The method returns before the dialog is shown, also on the main UI thread.
		/// </summary>
		/// <typeparam name="T">Type of result.</typeparam>
		/// <param name="Method">Method that shows the dialog, and returns the result.</param>
		/// <returns>Result of dialog.</returns>
		public static Task<T> ShowModal<T>(Func<T> Method)
		{
			TaskCompletionSource<T> Result = new();
			bool Start;

			void ShowDialog()
			{
				try
				{
					Mouse.OverrideCursor = null;
					Result.TrySetResult(Method());
				}
				catch (Exception ex)
				{
					Result.TrySetException(ex);
				}
			}

			lock (dialogQueue)
			{
				Start = dialogQueue.First is null;
				dialogQueue.AddLast(ShowDialog);
			}

			if (Start)
				currentInstance.Dispatcher.BeginInvoke(DoDialogs);

			return Result.Task;
		}

		private static void DoDialogs()
		{
			Action ShowDialog = null;

			while (true)
			{
				lock (dialogQueue)
				{
					if (ShowDialog is not null)
						dialogQueue.RemoveFirst();

					ShowDialog = dialogQueue.First?.Value;
					if (ShowDialog is null)
						return;
				}

				ShowDialog();
			}
		}

		/// <summary>
		/// Prompts the user for input.
		/// </summary>
		/// <param name="Title">Dialog title.</param>
		/// <param name="Label">Label to display to the user.</param>
		/// <param name="Text">Pre-filled input value.</param>
		/// <returns>Text input by the user, null if Cancel has been pressed.</returns>
		public static string PromptUser(string Title, string Label)
		{
			return PromptUser(Title, Label, string.Empty);
		}

		/// <summary>
		/// Prompts the user for input.
		/// </summary>
		/// <param name="Title">Dialog title.</param>
		/// <param name="Label">Label to display to the user.</param>
		/// <param name="Text">Pre-filled input value.</param>
		/// <returns>Text input by the user, null if Cancel has been pressed.</returns>
		public static string PromptUser(string Title, string Label, string Text)
		{
			return PromptUser(Title, Label, Text, "OK", "Cancel");
		}

		/// <summary>
		/// Prompts the user for input.
		/// </summary>
		/// <param name="Title">Dialog title.</param>
		/// <param name="Label">Label to display to the user.</param>
		/// <param name="Text">Pre-filled input value.</param>
		/// <param name="OkButton">Text of the OK button.</param>
		/// <param name="CancelButton">Text of the Cancel button.</param>
		/// <returns>Text input by the user, null if Cancel has been pressed.</returns>
		public static string PromptUser(string Title, string Label, string Text, string OkButton, string CancelButton)
		{
			PromptDialog Dialog = new()
			{
				Owner = DialogOwner
			};
			PromptModel Model = new(Dialog)
			{
				Title = Title,
				Label = Label,
				Text = Text,
				OkText = OkButton,
				CancelText = CancelButton
			};

			bool? Result = Dialog.ShowDialog();
			if (Result.HasValue && Result.Value)
				return Model.Text;
			else
				return null;
		}

		/// <summary>
		/// Returns to default mouse pointer.
		/// </summary>
		public static void MouseDefault()
		{
			UpdateGui(() =>
			{
				Mouse.OverrideCursor = null;
				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Displays an hourglass cursor (or similar for waiting purposes).
		/// </summary>
		public static void MouseHourglass()
		{
			UpdateGui(() =>
			{
				Mouse.OverrideCursor = Cursors.Wait;
				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Displays a cursor showing that something is being done in the background, while the application can be used.
		/// </summary>
		public static void MouseAppStarting()
		{
			UpdateGui(() =>
			{
				Mouse.OverrideCursor = Cursors.AppStarting;
				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Calls a method from the Main UI thread. GUI updates are performed one at a time. The method should therefore only update
		/// the GUI, and not wait for network requests, or show dialogs, as other updates would have to wait. Dialogs are shown using
		/// <see cref="ShowModal{T}(Func{T})"/>.
		/// </summary>
		/// <param name="Method">Method to call.</param>
		/// <returns>If update was successful.</returns>
		public static Task<bool> UpdateGui(GuiDelegate Method)
		{
			return UpdateGui((State) => ((GuiDelegate)State)(), Method.Method.DeclaringType + "." + Method.Method.Name, Method);
		}

		/// <summary>
		/// Calls a method from the Main UI thread.
		/// </summary>
		/// <param name="Method">Method to call.</param>
		/// <param name="State">State object to pass on to the callback method.</param>
		/// <returns>If update was successful.</returns>
		public static Task<bool> UpdateGui(GuiDelegateWithParameter Method, object State)
		{
			return UpdateGui(Method, Method.Method.DeclaringType + "." + Method.Method.Name, State);
		}

		private static async Task<bool> UpdateGui(GuiDelegateWithParameter Method, string Name, object State)
		{
			if (currentInstance.Dispatcher.CheckAccess())
			{
				try
				{
					await Method(State);
					return true;
				}
				catch (Exception ex)
				{
					Log.Exception(ex);
					return false;
				}
			}
			else
			{
				bool Start;
				GuiUpdateTask Rec = new()
				{
					Method = Method,
					State = State,
					Name = Name,
					Requested = DateTime.Now,
				};

				lock (guiUpdateQueue)
				{
					Start = guiUpdateQueue.First is null;
					guiUpdateQueue.AddLast(Rec);
				}

				if (Start)
					_ = currentInstance.Dispatcher.BeginInvoke(DoUpdates);

				return await Rec.Done.Task;
			}
		}

		/// <summary>
		/// Calls an asynchronous method from the Main UI thread. The method can wait for network requests, as the queue used by
		/// <see cref="UpdateGui(GuiDelegate)"/> does not wait for it.
		/// </summary>
		/// <param name="Method">Method to call.</param>
		public static async Task CallOnGuiThread(Func<Task> Method)
		{
			await await currentInstance.Dispatcher.InvokeAsync(Method);
		}

		private static async Task DoUpdates()
		{
			try
			{
				DateTime Resumed = DateTime.Now;
				GuiUpdateTask Rec = null;
				GuiUpdateTask Prev;
				bool SlowPipeline = false;

				while (true)
				{
					lock (guiUpdateQueue)
					{
						if (Rec is not null)
							guiUpdateQueue.RemoveFirst();

						Prev = Rec;
						Rec = guiUpdateQueue.First?.Value;
						if (Rec is null)
							return;
					}

					try
					{
						Rec.Started = DateTime.Now;
						await Rec.Method(Rec.State);
						Rec.Done.TrySetResult(true);
					}
					catch (Exception ex)
					{
						Rec.Done.TrySetResult(false);
						Log.Exception(ex);
					}
					finally
					{
						Rec.Ended = DateTime.Now;
					}

					TimeSpan TS;

					if ((TS = Rec.Ended - Rec.Started).TotalSeconds >= 1)
						Log.Notice("GUI update method is slow: " + TS.ToString(), Rec.Name, Prev?.Name);
					else if (!SlowPipeline && (TS = (Rec.Ended - Rec.Requested)).TotalSeconds >= 1)
					{
						SlowPipeline = true;    // Reported once. Each notice reported results in another update.
						Log.Notice("GUI update pipeline is slow: " + TS.ToString(), Rec.Name, Prev?.Name);
					}

					if ((Rec.Ended - Resumed).TotalMilliseconds >= maxUpdateTime)
					{
						// Lets the GUI respond to the user, and show what has been updated, before continuing with the queue.

						await Dispatcher.Yield(DispatcherPriority.Background);
						Resumed = DateTime.Now;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);

				lock (guiUpdateQueue)
				{
					guiUpdateQueue.Clear();
				}
			}
		}

		private class GuiUpdateTask
		{
			public TaskCompletionSource<bool> Done = new();
			public GuiDelegateWithParameter Method;
			public object State;
			public string Name;
			public DateTime Requested;
			public DateTime Started;
			public DateTime Ended;
		}

		/// <summary>
		/// Opens links in all views, including links in contracts, reports and script results.
		/// </summary>
		private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
		{
			e.Handled = true;

			// Contracts and reports may come from remote parties. Only open web and mail links.

			if (e.Uri.IsAbsoluteUri &&
				(e.Uri.Scheme == Uri.UriSchemeHttp ||
				e.Uri.Scheme == Uri.UriSchemeHttps ||
				e.Uri.Scheme == Uri.UriSchemeMailto))
			{
				OpenUrl(e.Uri);
			}
		}

		/// <summary>
		/// Opens an URL in the currently selected browser using the Shell.
		/// </summary>
		/// <param name="Url">URL to open</param>
		public static void OpenUrl(Uri Url)
		{
			try
			{
				// AbsoluteUri keeps quotes and spaces escaped.

				Process.Start(new ProcessStartInfo(Url.AbsoluteUri)
				{
					UseShellExecute = true
				});
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
				ErrorBox(ex.Message);
			}
		}

		/// <summary>
		/// Opens an URL provided by a server or another party.
		/// </summary>
		/// <param name="Url">URL to open</param>
		public static void OpenUrl(string Url)
		{
			// The Shell also starts programs. References to files are therefore not opened.

			if (Uri.TryCreate(Url, UriKind.Absolute, out Uri Parsed) && !Parsed.IsFile)
				OpenUrl(Parsed);
			else
			{
				Log.Warning("URL not opened, as it is not a valid link.", Url);
				ErrorBox("The link cannot be opened: " + Url);
			}
		}

		#region Tab management

		// Note: Copy from IoTGateway WPF Client project, with permission

		private static BitmapImage closeIcon = null;
		private static BitmapImage closeIconMouseOver = null;

		private static BitmapImage CloseIcon => closeIcon ??= new BitmapImage(new Uri("../Graphics/symbol-delete-icon-gray.png", UriKind.Relative));
		private static BitmapImage CloseIconMouseOver => closeIconMouseOver ??= new BitmapImage(new Uri("../Graphics/symbol-delete-icon.png", UriKind.Relative));

		internal static TabItem NewTab(string HeaderText)
		{
			return NewTab(HeaderText, out TextBlock _);
		}

		internal static TabItem NewTab(string HeaderText, out TextBlock HeaderLabel)
		{
			TabItem Result = new();
			NewHeader(HeaderText, Result, out HeaderLabel);
			return Result;
		}

		internal static void NewHeader(string HeaderText, TabItem Tab)
		{
			NewHeader(HeaderText, Tab, out TextBlock _);
		}

		internal static void NewHeader(string HeaderText, TabItem Tab, out TextBlock HeaderLabel)
		{
			StackPanel Header = new()
			{
				Orientation = Orientation.Horizontal
			};

			Image CloseImage = new()
			{
				Source = CloseIcon,
				Width = 16,
				Height = 16,
				ToolTip = "Close tab"
			};

			HeaderLabel = new TextBlock()
			{
				Text = HeaderText,
				Margin = new Thickness(0, 0, 5, 0)
			};

			Header.Children.Add(HeaderLabel);
			Header.Children.Add(CloseImage);

			CloseImage.MouseLeftButtonDown += CloseImage_MouseLeftButtonDown;
			CloseImage.MouseEnter += CloseImage_MouseEnter;
			CloseImage.MouseLeave += CloseImage_MouseLeave;
			CloseImage.Tag = Tab;

			Tab.Header = Header;
		}

		private static void CloseImage_MouseLeave(object sender, MouseEventArgs e)
		{
			if (sender is Image Image)
				Image.Source = CloseIcon;
		}

		private static void CloseImage_MouseEnter(object sender, MouseEventArgs e)
		{
			if (sender is Image Image)
				Image.Source = CloseIconMouseOver;
		}

		private static void CloseImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
		{
			if (sender is Image { Tag: TabItem Item })
			{
				MainWindow.currentInstance?.TabControl?.Items.Remove(Item);
				if (Item.Content != null && Item.Content is IDisposable Disposable)
					Disposable.Dispose();
			}
		}

		public static void SelectTab(UserControl Tab)
		{
			foreach (TabItem Item in currentInstance.TabControl.Items)
			{
				if (Item.Content == Tab)
				{
					currentInstance.TabControl.SelectedItem = Item;
					break;
				}
			}
		}

		#endregion

		#endregion

		private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (e.OriginalSource == this.TabControl &&      // Lists in the tabs raise the same event.
				this.TabControl.SelectedItem is TabItem TabItem &&
				TabItem.Content is ISelectableTab SelectableTab)
			{
				SelectableTab.Selected();
			}
		}
	}
}
