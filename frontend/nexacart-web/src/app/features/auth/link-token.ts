import { Location } from '@angular/common';
import { inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { LinkToken } from '../../core/auth/models/auth.models';

/**
 * Reads the values of an emailed link, and removes them from the address bar and the history, where the next person at
 * the computer could find them. Returns null when the link is incomplete.
 */
export function takeLinkToken(): LinkToken | null {
  const location = inject(Location);
  const values = new URLSearchParams(inject(ActivatedRoute).snapshot.fragment ?? '');
  location.replaceState(location.path());

  const userId = Number(values.get('userId'));
  const token = values.get('token');
  return Number.isInteger(userId) && userId > 0 && token ? { userId, token } : null;
}
