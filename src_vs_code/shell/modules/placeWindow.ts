// What this window is for a place that another, local window shall open (`src/recentWorkspaces.ts`).
import * as vscode from 'vscode';
import type { PlaceWindow } from '../../src/recentWorkspaces';

export const placeWindow = (): PlaceWindow => ({ remoteName: vscode.env.remoteName, distro: process.env['WSL_DISTRO_NAME'] ?? '' });
