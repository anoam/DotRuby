# Run only with pinned CRuby 3.3.14 miniruby; see README.md.
# Both native case flags select swap specials for titlecase characters.
(0..0x10ffff).each do |n|
 next if n>=0xd800 && n<=0xdfff
 s=n.chr(Encoding::UTF_8)
 d=s.swapcase
 b=s.dup
 changed=b.swapcase!
 abort "bang divergence" unless b==d && (!changed.nil?)==(s!=d)
 abort "lithuanian divergence" unless s.swapcase(:lithuanian)==d
 t=s.swapcase(:turkic)
 expected=n==0x69 ? "\u0130" : n==0x49 ? "\u0131" : n==0x130 ? "i" : d
 abort "turkic divergence" unless t==expected
 puts "%X\t%s" % [n,d.bytes.map { |v| "%02X" % v }.join] if s!=d
end
