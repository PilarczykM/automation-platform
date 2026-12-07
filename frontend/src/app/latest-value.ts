import { Resource, WritableSignal, linkedSignal } from '@angular/core';

export function latestValue<T>(resource: Resource<T | undefined>): WritableSignal<T | null> {
  return linkedSignal<T | undefined, T | null>({
    source: () => (resource.hasValue() ? resource.value() : undefined),
    computation: (next, previous) => next ?? previous?.value ?? null,
  });
}
