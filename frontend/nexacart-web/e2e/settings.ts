/** Next to the usual ports, so the tests can run while the store is open for development. */
export const API_URL = 'http://localhost:5101';
export const WEB_URL = 'http://localhost:4301';

/** Only exists in the database of these tests, which is made anew for every run. */
export const EMPLOYEE = { email: 'employee@example.com', password: 'e2e-Only-Passw0rd' };
