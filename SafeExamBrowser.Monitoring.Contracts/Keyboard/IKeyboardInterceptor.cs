/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

namespace SafeExamBrowser.Monitoring.Contracts.Keyboard
{
	/// <summary>
	/// Intercepts all keyboard input (except the Secure Attention Sequence: https://en.wikipedia.org/wiki/Secure_attention_key).
	/// </summary>
	public interface IKeyboardInterceptor
	{
		/// <summary>
		/// Event fired when the user requests the activation of the God mode.
		/// </summary>
		event GodModeRequestedEventHandler GodModeRequested;

		/// <summary>
		/// Determines whether the God mode window is currently active, in which case clipboard shortcuts must be allowed.
		/// </summary>
		void SetGodModeActive(bool active);

		/// <summary>
		/// Starts intercepting keyboard input.
		/// </summary>
		void Start();

		/// <summary>
		/// Stops intercepting keyboard input.
		/// </summary>
		void Stop();
	}
}
