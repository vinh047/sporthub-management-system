const hasTimezoneSuffix = /(?:Z|[+-]\d{2}:\d{2})$/i;

export const utcMillis = (value: string) =>
  Date.parse(hasTimezoneSuffix.test(value) ? value : `${value}Z`);
