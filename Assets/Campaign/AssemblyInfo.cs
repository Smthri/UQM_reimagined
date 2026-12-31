#if UNITY_EDITOR
using System.Runtime.CompilerServices;

// Let the Unity checks exercise campaign callbacks without reflection.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif
