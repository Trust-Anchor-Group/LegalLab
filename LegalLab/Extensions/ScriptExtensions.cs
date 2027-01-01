using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Waher.Networking.XMPP.Contracts;
using Waher.Script;
using Waher.Script.Model;
using Waher.Script.Operators.Vectors;
using Waher.Script.Xml.Model;

namespace LegalLab.Extensions
{
	/// <summary>
	/// Static class with script extensions.
	/// </summary>
	public static class ScriptExtensions
	{
		/// <summary>
		/// Evaluates the script of a note command, which generates the note. The script is written by the creator of the token, and is
		/// only evaluated if it is permitted by <see cref="ExternalScript"/>. It can also contain XML, as notes can consist of XML.
		/// </summary>
		/// <param name="Script">Parsed script.</param>
		/// <param name="Variables">Variables available to the script.</param>
		/// <returns>Generated note.</returns>
		/// <exception cref="UnauthorizedAccessException">If the script is not permitted.</exception>
		public static async Task<object> EvaluateNoteScriptAsync(this Expression Script, Variables Variables)
		{
			if (Script.Depth > Expression.MaxNestingDepth)
				throw new UnauthorizedAccessException("Script not permitted: Nested too deeply.");

			// ExternalScript does not permit XML, as contracts do not need it. XML in script only creates an XML document from its
			// contents. A copy of the script is therefore checked, in which XML has been replaced by the script it contains.

			Expression Copy = new(Script.Script);
			Copy.ForAll(ReplaceXml, null, SearchMethod.DepthFirst);

			await ExternalScript.CheckLayoutScript(Copy, Variables);
			Script.NestedScriptCheck = Copy.NestedScriptCheck;

			return await Script.EvaluateAsync(Variables);
		}

		/// <summary>
		/// Replaces XML with a vector, containing the script in its attributes and values.
		/// </summary>
		/// <param name="Node">Script node.</param>
		/// <param name="NewNode">Node to replace <paramref name="Node"/> with, or null if it is kept.</param>
		/// <param name="State">State object.</param>
		/// <returns>If the search should continue.</returns>
		private static bool ReplaceXml(ScriptNode Node, out ScriptNode NewNode, object State)
		{
			NewNode = null;

			if (Node is XmlScriptDocument)
			{
				List<ScriptNode> Contents = [];

				bool AddContents(ScriptNode Child, out ScriptNode NewChild, object State2)
				{
					NewChild = null;

					if (Child is not XmlScriptNode && Child.Parent is XmlScriptNode)
						Contents.Add(Child);

					return true;
				}

				// If not all XML has been searched, it is kept, and the script is not permitted.

				if (Node.ForAllChildNodes(AddContents, null, SearchMethod.TreeOrder))
					NewNode = new VectorDefinition([.. Contents], Node.Start, Node.Length, Node.Expression);
			}

			return true;
		}
	}
}
