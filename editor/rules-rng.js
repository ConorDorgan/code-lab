// A copy of Rng: the same seed gives the same numbers as the C# one.
const M = (1n << 64n) - 1n;

export class Rng {
  constructor(seed) { this.state = BigInt(seed) & M; }
  nextULong() {
    this.state = (this.state + 0x9E3779B97F4A7C15n) & M;
    let z = this.state;
    z = ((z ^ (z >> 30n)) * 0xBF58476D1CE4E5B9n) & M;
    z = ((z ^ (z >> 27n)) * 0x94D049BB133111EBn) & M;
    return z ^ (z >> 31n);
  }
  nextDouble() { return Number(this.nextULong() >> 11n) / 2 ** 53; }
  nextInt(max) { return Math.floor(this.nextDouble() * max); }
}
