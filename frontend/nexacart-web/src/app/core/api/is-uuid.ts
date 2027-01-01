/** Whether text from an address can be an id. The API refuses a request with anything else. */
export const isUuid = (value: string): boolean =>
  /^[\da-f]{8}(-[\da-f]{4}){3}-[\da-f]{12}$/i.test(value);
