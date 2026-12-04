import { photos as base } from './photosBase'
import { photos as more1 } from './photosMore1'
import { photos as more2 } from './photosMore2'
import { photos as more3 } from './photosMore3'

/** Photo galleries for the demo catalogue, keyed by product name (first image is the main one). */
export const photos: Record<string, string[]> = {
  ...Object.fromEntries(Object.entries(base).map(([k, v]) => [k, [v]])),
  ...more1,
  ...more2,
  ...more3,
}
